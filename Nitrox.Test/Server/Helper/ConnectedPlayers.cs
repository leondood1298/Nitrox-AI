using System.Collections.Concurrent;
using System.Net;
using NitroxClient.GameLogic.PlayerLogic.PlayerPreferences;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.MultiplayerSession;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.Serialization;
using Nitrox.Server.Subnautica.Services;
using NSubstitute;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Test.Server.Helper;

/// <summary>
///     A real <see cref="PlayerManager" /> with players connected the way the server connects them.
/// </summary>
internal sealed class ConnectedPlayers
{
    private readonly SessionManager sessionManager = new(new ISessionCleaner.Trigger(() => []), NullLogger<SessionManager>.Instance);
    private int nextPort = 20000;

    // Made once per key name: making RSA keys is slow
    private static readonly ConcurrentDictionary<string, string> privateKeysByName = new();

    private readonly WorldIdentity worldIdentity;

    public PlayerManager PlayerManager { get; }
    public BanService BanService { get; }
    public SubnauticaServerOptions Options { get; }

    public ConnectedPlayers(WorldIdentity? worldIdentity = null, SubnauticaServerOptions? options = null)
    {
        Options = options ?? new SubnauticaServerOptions();
        // The ban check a connecting player goes through waits until the ban list has been loaded, which happens when
        // the service starts. No save has this name, so there is no ban file to read.
        ServerStartOptions startOptions = new() { SaveName = $"test-{Guid.NewGuid():N}" };
        this.worldIdentity = worldIdentity ?? new WorldIdentity(Microsoft.Extensions.Options.Options.Create(startOptions), NullLogger<WorldIdentity>.Instance);
        BanService = new BanService(new ServerJsonSerializer(NullLogger<ServerJsonSerializer>.Instance), Microsoft.Extensions.Options.Options.Create(startOptions), NullLogger<BanService>.Instance);
        BanService.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
        BanService.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        PlayerManager = new PlayerManager(sessionManager, BanService, Microsoft.Extensions.Options.Options.Create(Options), NullLogger<PlayerManager>.Instance, this.worldIdentity);
    }

    public SessionManager SessionManager => sessionManager;

    public static string PublicKeyOf(string key) => PlayerKeys.Prove(PrivateKeyOf(key), "", "challenge").Proof.PublicKey;

    public PlayerKeys.Proof Prove(string key, string challenge) => PlayerKeys.Prove(PrivateKeyOf(key), worldIdentity.Value, challenge).Proof;

    private static string PrivateKeyOf(string key) => privateKeysByName.GetOrAdd(key, _ => PlayerKeys.Prove("", "", "challenge").PrivateKeyXml);

    public ServerPlayer Connect(string name, string key = "key")
    {
        SessionId sessionId = Reserve(name, key, out MultiplayerSessionReservation reservation);
        reservation.ReservationState.Should().Be(MultiplayerSessionReservationState.RESERVED);
        return PlayerManager.CreatePlayerData(sessionId, out _);
    }

    /// <param name="key">Empty for a client that proves no key.</param>
    public SessionId Reserve(string name, string key, out MultiplayerSessionReservation reservation, IPAddress? address = null, Optional<string> password = default)
    {
        IPEndPoint endPoint = new(address ?? IPAddress.Loopback, nextPort++);
        SessionId sessionId = sessionManager.GetOrCreateSession(endPoint).Id;
        string challenge = PlayerManager.IssueJoinChallenge(sessionId);
        PlayerKeys.Proof? proof = string.IsNullOrEmpty(key) ? null : Prove(key, challenge);
        AuthenticationContext authentication = new(name, password, proof?.PublicKey ?? "", proof?.Signature ?? "");
        reservation = PlayerManager.ReservePlayerContext(sessionId, endPoint, new PlayerSettings(new NitroxColor(1f, 1f, 1f)), authentication);
        return sessionId;
    }

    public SessionId Reserve(Func<string, AuthenticationContext> authenticationForChallenge, out MultiplayerSessionReservation reservation)
    {
        IPEndPoint endPoint = new(IPAddress.Loopback, nextPort++);
        SessionId sessionId = sessionManager.GetOrCreateSession(endPoint).Id;
        string challenge = PlayerManager.IssueJoinChallenge(sessionId);
        reservation = PlayerManager.ReservePlayerContext(sessionId, endPoint, new PlayerSettings(new NitroxColor(1f, 1f, 1f)), authenticationForChallenge(challenge));
        return sessionId;
    }

    public void Disconnect(SessionId sessionId)
    {
        PlayerManager.OnEventAsync(new ISessionCleaner.Args(new SessionManager.Session(sessionId, new IPEndPoint(IPAddress.Loopback, 1)), 0)).GetAwaiter().GetResult();
    }

    public static List<T> SentTo<T>(IPacketSender packetSender, ServerPlayer player) where T : Packet
    {
        return packetSender.ReceivedCalls()
                           .Where(call => call.GetMethodInfo().Name == nameof(IPacketSender.SendPacketAsync) && Equals(call.GetArguments()[1], player.SessionId))
                           .Select(call => call.GetArguments()[0])
                           .OfType<T>()
                           .ToList();
    }

    public static List<T> SentToAll<T>(IPacketSender packetSender) where T : Packet
    {
        return packetSender.ReceivedCalls()
                           .Where(call => call.GetMethodInfo().Name == nameof(IPacketSender.SendPacketToAllAsync))
                           .Select(call => call.GetArguments()[0])
                           .OfType<T>()
                           .ToList();
    }
}

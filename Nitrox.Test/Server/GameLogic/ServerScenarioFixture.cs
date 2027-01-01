using Nitrox.Model.Networking;
using Nitrox.Server.Subnautica.Services;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities.Spawning;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.Packets.Processors;
using Nitrox.Test.Server.Helper;
using NSubstitute;
using Packet = Nitrox.Model.Packets.Packet;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Test.Server.GameLogic;

/// <summary>
///     In-process server with two players: the real packet processors on a real entity registry and lock table; what is sent is only recorded.
/// </summary>
internal sealed class ServerScenarioFixture
{
    private readonly SimulationOwnershipRequestProcessor ownershipRequestProcessor;
    private readonly EntitySpawnedByClientProcessor spawnProcessor;

    internal IPacketSender PacketSender { get; } = Substitute.For<IPacketSender>();
    internal EntityRegistry EntityRegistry { get; } = new(NullLogger<EntityRegistry>.Instance);
    internal SimulationOwnershipData Ownership { get; } = new();
    internal EntitySimulation EntitySimulation { get; }
    internal WorldEntityManager WorldEntityManager { get; }
    internal ItemClaims ItemClaims { get; }
    internal ServerPlayer PlayerA { get; }
    internal ServerPlayer PlayerB { get; }

    /// <param name="connectedPlayers">For tests of what is passed on to the other players: the fixture's two players are then connected.</param>
    internal ServerScenarioFixture(ConnectedPlayers? connectedPlayers = null)
    {
        PlayerManager playerManager = connectedPlayers?.PlayerManager ?? new PlayerManager(null!, null!, null!, NullLogger<PlayerManager>.Instance, null!);
        PlayerA = connectedPlayers?.Connect("PlayerA") ?? CreatePlayer(1, "A");
        PlayerB = connectedPlayers?.Connect("PlayerB") ?? CreatePlayer(2, "B");
        // Batch spawning and progress reporting are not part of these scenarios.
        WorldEntityManager = new WorldEntityManager(PacketSender, EntityRegistry, null!, playerManager, null!, NullLogger<WorldEntityManager>.Instance, new SpawnedBatches());
        EntitySimulation = new EntitySimulation(PacketSender, EntityRegistry, WorldEntityManager, Ownership, playerManager, NullLogger<EntitySimulation>.Instance);
        TimeService timeService = new(PacketSender, new NtpSyncer(), NullLoggerFactory.Instance, NullLogger<TimeService>.Instance);
        ItemClaims = new ItemClaims(EntityRegistry, playerManager, timeService, TimeProvider.System);
        ownershipRequestProcessor = new(EntitySimulation, EntityRegistry, Ownership);
        spawnProcessor = new(playerManager, EntityRegistry, WorldEntityManager, EntitySimulation, ItemClaims, new RepairedBaseLeaks(),
            NullLogger<EntitySpawnedByClientProcessor>.Instance);
    }

    internal List<T> Sent<T>() where T : Packet => PacketSender.ReceivedCalls().Select(call => call.GetArguments()[0]).OfType<T>().ToList();

    internal List<T> SentToAll<T>() where T : Packet => SentBy<T>(nameof(IPacketSender.SendPacketToAllAsync));

    internal List<T> SentToOthers<T>() where T : Packet => SentBy<T>(nameof(IPacketSender.SendPacketToOthersAsync));

    internal List<T> SentTo<T>(ServerPlayer player) where T : Packet => ConnectedPlayers.SentTo<T>(PacketSender, player);

    private List<T> SentBy<T>(string sendMethod) where T : Packet =>
        PacketSender.ReceivedCalls().Where(call => call.GetMethodInfo().Name == sendMethod).Select(call => call.GetArguments()[0]).OfType<T>().ToList();

    internal Task SpawnByClientAsync(ServerPlayer player, Entity entity, bool requireSimulation = true) =>
        spawnProcessor.Process(Context(player), new EntitySpawnedByClient(entity, false, requireSimulation));

    internal Task DisconnectAsync(ServerPlayer player) =>
        EntitySimulation.OnEventAsync(new ISessionCleaner.Args(new SessionManager.Session(player.SessionId, new IPEndPoint(IPAddress.Loopback, 11000)), 1));

    internal async Task<SimulationOwnershipResponse> RequestOwnershipAsync(ServerPlayer player, NitroxId entityId, SimulationLockType lockType)
    {
        int alreadyAnswered = SentTo<SimulationOwnershipResponse>(player).Count;
        await ownershipRequestProcessor.Process(Context(player), new SimulationOwnershipRequest(player.SessionId, entityId, lockType));
        return SentTo<SimulationOwnershipResponse>(player).Skip(alreadyAnswered).Single();
    }

    internal AuthProcessorContext Context(ServerPlayer player) => new(player, PacketSender);

    private static ServerPlayer CreatePlayer(ushort sessionId, string name) => new(
        (PeerId)(uint)sessionId,
        (SessionId)sessionId,
        name,
        false,
        null,
        NitroxVector3.Zero,
        NitroxQuaternion.Identity,
        new NitroxId($"00000000-0000-0000-0000-{sessionId:D12}"),
        Optional.Empty,
        Perms.PLAYER,
        new PlayerStatsData(45f, 45f, 100f, 100f, 100f, 0f),
        SubnauticaGameMode.SURVIVAL,
        Array.Empty<NitroxTechType>(),
        Array.Empty<Optional<NitroxId>>(),
        new Dictionary<string, NitroxId>(),
        new Dictionary<string, float>(),
        new Dictionary<string, PingInstancePreference>(),
        new List<int>(),
        false,
        false);
}

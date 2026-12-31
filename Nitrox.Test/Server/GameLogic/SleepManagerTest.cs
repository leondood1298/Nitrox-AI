using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Networking;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;
using Nitrox.Test.Server.Helper;
using NSubstitute;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Test.Server.GameLogic;

/// <summary>
///     The night passes when everyone who has finished joining is in bed; a player still loading does not count.
/// </summary>
[TestClass]
public sealed class SleepManagerTest
{
    private readonly ConnectedPlayers players = new();
    private IPacketSender packetSender;
    private SleepManager sleepManager;

    [TestInitialize]
    public void Init()
    {
        packetSender = Substitute.For<IPacketSender>();
        TimeService timeService = new(packetSender, new NtpSyncer(), NullLoggerFactory.Instance, NullLogger<TimeService>.Instance);
        sleepManager = new SleepManager(packetSender, players.PlayerManager, timeService);
    }

    [TestMethod]
    public void TheNightPassesOnceEveryoneInTheGameIsInBed()
    {
        ServerPlayer alice = Connect("Alice");
        ServerPlayer bruno = Connect("Bruno");
        players.Connect("Loading").HasFinishedInitialSync = false;

        Task aliceEnters = sleepManager.PlayerEnteredBed(alice);
        Task brunoEnters = sleepManager.PlayerEnteredBed(bruno);

        ConnectedPlayers.SentToAll<SleepStatusUpdate>(packetSender).Select(status => (status.PlayersInBed, status.TotalPlayers)).Should().Equal((1, 2), (2, 2));
        aliceEnters.IsCompleted.Should().BeTrue();
        brunoEnters.IsCompleted.Should().BeFalse("the night is passing");
    }

    [TestMethod]
    public void TheLeavingPlayerDoesNotCount()
    {
        ServerPlayer stays = Connect("Stays");
        ServerPlayer leaves = Connect("Leaves");
        _ = sleepManager.PlayerEnteredBed(stays);

        Task leaving = sleepManager.OnEventAsync(new ISessionCleaner.Args(new SessionManager.Session(leaves.SessionId, new IPEndPoint(IPAddress.Loopback, 1)), 1));

        packetSender.Received(1).SendPacketToOthersAsync(Arg.Is<SleepStatusUpdate>(status => status.PlayersInBed == 1 && status.TotalPlayers == 1), leaves.SessionId);
        leaving.IsCompleted.Should().BeFalse("the night is passing");
    }

    private ServerPlayer Connect(string name)
    {
        ServerPlayer player = players.Connect(name);
        player.HasFinishedInitialSync = true;
        return player;
    }
}

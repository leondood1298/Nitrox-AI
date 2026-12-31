using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.GameLogic;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A player who was given an entity it cannot simulate (the object does not exist on its side) hands it back.
/// </summary>
[TestClass]
public sealed class SimulationOwnershipReleaseProcessorTest
{
    private ServerScenarioFixture scenario;
    private ConnectedPlayers players;
    private SimulationOwnershipReleaseProcessor processor;
    private IPacketSender packetSender;
    private Player releasingPlayer;
    private ModuleEntity source;

    [TestInitialize]
    public void Init()
    {
        scenario = new ServerScenarioFixture();
        players = new ConnectedPlayers();
        processor = new SimulationOwnershipReleaseProcessor(players.PlayerManager, scenario.EntitySimulation, scenario.EntityRegistry, new BasePowerDiagnostics());
        packetSender = Substitute.For<IPacketSender>();
        releasingPlayer = players.Connect("Releasing");

        source = ModuleEntity.MakeEmpty();
        source.Id = new NitroxId();
        scenario.EntityRegistry.AddEntity(source);
        Assert.IsTrue(scenario.Ownership.TryAcquire(source.Id, releasingPlayer, SimulationLockType.TRANSIENT));
    }

    [TestMethod]
    public async Task ReleasedEntityGoesToAnotherConnectedPlayer()
    {
        Player otherPlayer = players.Connect("Other");

        await processor.Process(new AuthProcessorContext(releasingPlayer, packetSender), new SimulationOwnershipRelease(source.Id));

        Assert.AreEqual(otherPlayer, scenario.Ownership.GetPlayerForLock(source.Id));
        Assert.AreEqual(0, ConnectedPlayers.SentToAll<DropSimulationOwnership>(packetSender).Count);
    }

    [TestMethod]
    public async Task ReleasedEntityWithNobodyElseIsAnnouncedAsDropped()
    {
        // The server then applies consumption from a power source itself, and the next player to join gets it.
        await processor.Process(new AuthProcessorContext(releasingPlayer, packetSender), new SimulationOwnershipRelease(source.Id));

        Assert.IsNull(scenario.Ownership.GetPlayerForLock(source.Id));
        CollectionAssert.AreEqual(new[] { source.Id }, ConnectedPlayers.SentToAll<DropSimulationOwnership>(packetSender).Single().EntityIds);
    }

    [TestMethod]
    public async Task ReleaseByAPlayerWhoDoesNotSimulateTheEntityChangesNothing()
    {
        Player otherPlayer = players.Connect("Other");

        await processor.Process(new AuthProcessorContext(otherPlayer, packetSender), new SimulationOwnershipRelease(source.Id));
        await processor.Process(new AuthProcessorContext(otherPlayer, packetSender), new SimulationOwnershipRelease(new NitroxId()));

        Assert.AreEqual(releasingPlayer, scenario.Ownership.GetPlayerForLock(source.Id));
        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());
    }

    [TestMethod]
    public async Task CreatureMissingInTheOnlyGameThatSeesItIsSentAgainWithItsSimulation()
    {
        WorldEntity creature = AddCreatureSeenBy(releasingPlayer);

        await processor.Process(new AuthProcessorContext(releasingPlayer, packetSender), new SimulationOwnershipRelease(creature.Id));

        // Its lock waits in that game for the object, which a second report says did not come
        Assert.AreEqual(releasingPlayer, scenario.Ownership.GetPlayerForLock(creature.Id));
        await packetSender.Received(1).SendPacketAsync(Arg.Is<SpawnEntities>(spawn => spawn.Entities.Single() == creature && spawn.SimulatedEntities.Single().SessionId == releasingPlayer.SessionId),
                                                       releasingPlayer.SessionId);
        Assert.AreEqual(0, ConnectedPlayers.SentToAll<DropSimulationOwnership>(packetSender).Count);

        packetSender.ClearReceivedCalls();
        await processor.Process(new AuthProcessorContext(releasingPlayer, packetSender), new SimulationOwnershipRelease(creature.Id));

        // Reported again at once: its spawn failed again, so it is neither sent again nor kept by that game
        Assert.IsNull(scenario.Ownership.GetPlayerForLock(creature.Id));
        await packetSender.DidNotReceive().SendPacketAsync(Arg.Any<SpawnEntities>(), releasingPlayer.SessionId);
        Assert.AreEqual(1, ConnectedPlayers.SentToAll<DropSimulationOwnership>(packetSender).Count);
    }

    [TestMethod]
    public void CreatureMissingAgainLaterIsSentAgainWithItsSimulationEveryTime()
    {
        WorldEntity creature = AddCreatureSeenBy(releasingPlayer);
        DateTimeOffset now = DateTimeOffset.UnixEpoch;

        for (int report = 0; report < 3; report++)
        {
            now += Player.MISSING_REPORT_SPAN;
            EntitySimulation.MissingReportAnswer answer = scenario.EntitySimulation.AnswerMissingReport(releasingPlayer, creature, [], now);

            // Nobody is left without a simulator beside the only player who sees it
            Assert.AreEqual(releasingPlayer.SessionId, answer.ResentWith!.Single().SessionId);
            Assert.AreEqual(releasingPlayer, scenario.Ownership.GetPlayerForLock(creature.Id));
        }
    }

    [TestMethod]
    public async Task MissingVehicleIsLeftToItsSurroundings()
    {
        Player otherPlayer = players.Connect("Other");
        VehicleEntity seamoth = new(new NitroxId(), 0f, new NitroxTransform(new NitroxVector3(-225, -15, 100), NitroxQuaternion.Identity, NitroxVector3.One), "seamoth",
                                    false, new NitroxId(), new NitroxTechType("Seamoth"), null);
        scenario.EntityRegistry.AddEntity(seamoth);
        Assert.IsTrue(scenario.Ownership.TryAcquire(seamoth.Id, releasingPlayer, SimulationLockType.TRANSIENT));

        await processor.Process(new AuthProcessorContext(releasingPlayer, packetSender), new SimulationOwnershipRelease(seamoth.Id));

        // Passing it on would only have the surroundings rule hand it back
        Assert.AreEqual(releasingPlayer, scenario.Ownership.GetPlayerForLock(seamoth.Id));
        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());
        Assert.IsFalse(otherPlayer.ReportedMissingRecently(seamoth.Id, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void MissingReportsAreForgottenWhenThePlayersCellsChange()
    {
        WorldEntity creature = AddCreatureSeenBy(releasingPlayer);
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        scenario.EntitySimulation.AnswerMissingReport(releasingPlayer, creature, [], now);

        releasingPlayer.AddCells([new AbsoluteEntityCell(new NitroxVector3(500, -30, 500), 0)]);

        Assert.IsFalse(releasingPlayer.ReportedMissingRecently(creature.Id, now));
        Assert.IsNotNull(scenario.EntitySimulation.AnswerMissingReport(releasingPlayer, creature, [], now).ResentWith);
    }

    [TestMethod]
    public async Task CreatureMissingInTwoGamesIsNotHandedBackAndForth()
    {
        Player otherPlayer = players.Connect("Other");
        WorldEntity creature = AddCreatureSeenBy(releasingPlayer);
        otherPlayer.AddCells([creature.AbsoluteEntityCell]);

        await processor.Process(new AuthProcessorContext(releasingPlayer, packetSender), new SimulationOwnershipRelease(creature.Id));
        Assert.AreEqual(otherPlayer, scenario.Ownership.GetPlayerForLock(creature.Id));
        await packetSender.Received(1).SendPacketAsync(Arg.Is<SpawnEntities>(spawn => spawn.SimulatedEntities.Count == 0), releasingPlayer.SessionId);

        await processor.Process(new AuthProcessorContext(otherPlayer, packetSender), new SimulationOwnershipRelease(creature.Id));

        // The first player reported it missing too: the other one gets it again, with its object
        Assert.AreEqual(otherPlayer, scenario.Ownership.GetPlayerForLock(creature.Id));
        await packetSender.Received(1).SendPacketAsync(Arg.Is<SpawnEntities>(spawn => spawn.SimulatedEntities.Count == 1), otherPlayer.SessionId);
    }

    private WorldEntity AddCreatureSeenBy(Player player)
    {
        WorldEntity creature = new(new NitroxVector3(-200, -30, 120), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Stalker"), 1, "stalker", false, new NitroxId(), null);
        scenario.EntityRegistry.AddEntity(creature);
        player.AddCells([creature.AbsoluteEntityCell]);
        Assert.IsTrue(scenario.Ownership.TryAcquire(creature.Id, player, SimulationLockType.TRANSIENT));
        return creature;
    }
}

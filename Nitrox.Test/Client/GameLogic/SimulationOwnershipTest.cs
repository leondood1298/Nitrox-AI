using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     The list of simulating players in the initial sync is made when a player begins to join. What the server
///     changes while that player loads is newer than the list.
/// </summary>
[TestClass]
public sealed class SimulationOwnershipTest
{
    private static readonly SessionId localSession = (SessionId)(ushort)1;
    private static readonly SessionId otherSession = (SessionId)(ushort)2;

    private readonly NitroxId sourceId = new();
    private readonly SimulationOwnership simulationOwnership;

    public SimulationOwnershipTest()
    {
        IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation(localSession));
        simulationOwnership = new SimulationOwnership(multiplayerSession, Substitute.For<IPacketSender>());
    }

    [TestMethod]
    public void InitialListGivesThisClientWhatItSimulates()
    {
        simulationOwnership.TreatInitialSimulatedEntity(Simulated(localSession));
        simulationOwnership.InitialListApplied();

        Assert.IsTrue(simulationOwnership.HasAnyLockType(sourceId));
    }

    [TestMethod]
    public void EntityGivenToThisClientWhileLoadingIsNotDroppedByTheOlderInitialList()
    {
        // The only player in the world left while this one was loading, so the server handed everything over.
        simulationOwnership.TreatSimulatedEntity(Simulated(localSession));

        simulationOwnership.TreatInitialSimulatedEntity(Simulated(otherSession));
        simulationOwnership.InitialListApplied();

        Assert.IsTrue(simulationOwnership.HasAnyLockType(sourceId));
    }

    [TestMethod]
    public void EntityTakenFromThisClientWhileLoadingIsNotGivenBackByTheOlderInitialList()
    {
        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession));

        simulationOwnership.TreatInitialSimulatedEntity(Simulated(localSession));
        simulationOwnership.InitialListApplied();

        Assert.IsFalse(simulationOwnership.HasAnyLockType(sourceId));
    }

    [TestMethod]
    public void EntityDroppedWhileLoadingIsNotGivenBackByTheOlderInitialList()
    {
        simulationOwnership.DropSimulationFrom(sourceId);

        simulationOwnership.TreatInitialSimulatedEntity(Simulated(localSession));
        simulationOwnership.InitialListApplied();

        Assert.IsFalse(simulationOwnership.HasAnyLockType(sourceId));
    }

    [TestMethod]
    public void ChangesAfterTheInitialListAreAppliedAsBefore()
    {
        simulationOwnership.TreatInitialSimulatedEntity(Simulated(otherSession));
        simulationOwnership.InitialListApplied();
        // The spawn queue is done
        simulationOwnership.ClearNewerSimulations();

        simulationOwnership.TreatSimulatedEntity(Simulated(localSession));
        Assert.IsTrue(simulationOwnership.HasAnyLockType(sourceId));

        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession));
        Assert.IsFalse(simulationOwnership.HasAnyLockType(sourceId));
    }

    [TestMethod]
    public void ItemAnotherPlayerHoldsExclusivelyIsKnownAsHeldUntilTheyLetGoOfIt()
    {
        // In their propulsion cannon, or in the mouth of a Stalker they simulate
        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession, SimulationLockType.EXCLUSIVE));
        Assert.IsTrue(simulationOwnership.IsHeldExclusivelyByAnotherPlayer(sourceId));

        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession, SimulationLockType.TRANSIENT));
        Assert.IsFalse(simulationOwnership.IsHeldExclusivelyByAnotherPlayer(sourceId), "Dropped: anybody may take it again.");
    }

    [TestMethod]
    public void ItemThisClientHoldsExclusivelyIsNotHeldByAnotherPlayer()
    {
        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession, SimulationLockType.EXCLUSIVE));

        simulationOwnership.ReceivedSimulationLockResponse(sourceId, true, SimulationLockType.EXCLUSIVE);

        Assert.IsFalse(simulationOwnership.IsHeldExclusivelyByAnotherPlayer(sourceId));
    }

    [TestMethod]
    public void ItemHeldExclusivelyWhenThisPlayerJoinsIsKnownAsHeld()
    {
        simulationOwnership.TreatInitialSimulatedEntity(Simulated(otherSession, SimulationLockType.EXCLUSIVE));
        simulationOwnership.InitialListApplied();

        Assert.IsTrue(simulationOwnership.IsHeldExclusivelyByAnotherPlayer(sourceId));
    }

    [TestMethod]
    public void NoLockIsAskedForOnceTheSessionHasEnded()
    {
        IMultiplayerSession endedSession = Substitute.For<IMultiplayerSession>();
        endedSession.Reservation.Returns((MultiplayerSessionReservation)null!);
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        SimulationOwnership afterSession = new(endedSession, packetSender);

        afterSession.RequestSimulationLock(sourceId, SimulationLockType.TRANSIENT);

        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());
    }

    [TestMethod]
    public void VehicleSpawnedHereThatAnotherPlayerSimulatesFollowsThatPlayer()
    {
        Assert.IsTrue(SimulationOwnership.ShouldFollowHolder(simulatedHere: false, isVehicle: true, hasReplicator: false),
            "A vehicle another player spawned or that came with the join or a cell must follow its holder's movement.");
        Assert.IsFalse(SimulationOwnership.ShouldFollowHolder(simulatedHere: true, isVehicle: true, hasReplicator: false), "This game moves its own.");
        Assert.IsFalse(SimulationOwnership.ShouldFollowHolder(simulatedHere: false, isVehicle: true, hasReplicator: true));
        Assert.IsFalse(SimulationOwnership.ShouldFollowHolder(simulatedHere: false, isVehicle: false, hasReplicator: false));
    }

    [TestMethod]
    public void EntityAnotherPlayerSimulatesIsKnownAsSuchUntilItIsDropped()
    {
        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession));
        Assert.IsTrue(simulationOwnership.IsSimulatedByAnotherPlayer(sourceId),
            "A creature that stays still sends no position: its copy only knows from the ownership change that another game decides its hits.");

        simulationOwnership.DropSimulationFrom(sourceId);
        Assert.IsFalse(simulationOwnership.IsSimulatedByAnotherPlayer(sourceId), "Nobody simulates it after a drop.");
    }

    [TestMethod]
    public void EntityThisClientSimulatesIsNotSimulatedByAnotherPlayer()
    {
        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession));
        simulationOwnership.TreatSimulatedEntity(Simulated(localSession));

        Assert.IsFalse(simulationOwnership.IsSimulatedByAnotherPlayer(sourceId));
    }

    [TestMethod]
    public void EntityTheServerHoldsIsNotSimulatedByAnotherPlayer()
    {
        Assert.IsFalse(SimulationOwnership.IsAnotherPlayersSimulation(false, (SessionId)SessionId.SERVER_ID));
        Assert.IsTrue(SimulationOwnership.IsAnotherPlayersSimulation(false, otherSession));
        Assert.IsFalse(SimulationOwnership.IsAnotherPlayersSimulation(true, localSession));
    }

    [TestMethod]
    public void EntityGivenWithACellButNeverSpawnedHereIsGivenBackWhenTheSpawnQueueIsDone()
    {
        IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation(localSession));
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        SimulationOwnership ownership = new(multiplayerSession, packetSender);
        NitroxId spawnedId = new();
        ownership.RegisterNewerSimulation(sourceId, Simulated(localSession));
        ownership.RegisterNewerSimulation(spawnedId, new SimulatedEntity(spawnedId, localSession, false, SimulationLockType.TRANSIENT));
        ownership.ApplyNewerSimulation(spawnedId);

        Assert.IsTrue(ownership.IsAwaitingSpawn(sourceId));
        ownership.ClearNewerSimulations();

        Assert.IsTrue(ownership.HasAnyLockType(spawnedId));
        Assert.IsFalse(ownership.IsAwaitingSpawn(sourceId));
        packetSender.Received(1).Send(Arg.Is<SimulationOwnershipRelease>(release => release.Id == sourceId));
        packetSender.DidNotReceive().Send(Arg.Is<SimulationOwnershipRelease>(release => release.Id == spawnedId));
    }

    [TestMethod]
    public void AGrantForAnEntityStillToSpawnReplacesTheOlderOne()
    {
        simulationOwnership.TreatSimulatedEntity(Simulated(otherSession));

        simulationOwnership.TreatSimulatedEntity(Simulated(localSession));

        Assert.IsTrue(simulationOwnership.IsAwaitingSpawn(sourceId));
        Assert.IsFalse(simulationOwnership.HasAnyLockType(sourceId), "Taken once its object exists.");
    }

    [TestMethod]
    public void AnotherPlayersEntityThatIsNotSpawnedHereIsNotReportedMissing()
    {
        IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation(localSession));
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        SimulationOwnership ownership = new(multiplayerSession, packetSender);

        ownership.RegisterNewerSimulation(sourceId, Simulated(otherSession));

        Assert.IsFalse(ownership.IsAwaitingSpawn(sourceId));
        ownership.ClearNewerSimulations();
        packetSender.DidNotReceive().Send(Arg.Any<SimulationOwnershipRelease>());
    }

    [TestMethod]
    public void EntityGivenLaterWithoutItsObjectHereIsReportedMissingUnlessItMayStillSpawn()
    {
        IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation(localSession));
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        SimulationOwnership ownership = new(multiplayerSession, packetSender);
        NitroxId queuedId = new();
        NitroxId presentId = new();

        ownership.TreatSimulationChange(Simulated(localSession), false, false);
        ownership.TreatSimulationChange(new SimulatedEntity(queuedId, localSession, false, SimulationLockType.TRANSIENT), false, true);
        ownership.TreatSimulationChange(new SimulatedEntity(presentId, localSession, false, SimulationLockType.TRANSIENT), true, false);

        Assert.IsFalse(ownership.HasAnyLockType(sourceId));
        packetSender.Received(1).Send(Arg.Is<SimulationOwnershipRelease>(release => release.Id == sourceId));
        Assert.IsTrue(ownership.IsAwaitingSpawn(queuedId));
        Assert.IsTrue(ownership.HasAnyLockType(presentId));
        packetSender.DidNotReceive().Send(Arg.Is<SimulationOwnershipRelease>(release => release.Id != sourceId));
    }

    private SimulatedEntity Simulated(SessionId by, SimulationLockType lockType = SimulationLockType.TRANSIENT) => new(sourceId, by, false, lockType);
}

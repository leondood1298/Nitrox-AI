using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public class MissingEntitiesTest
{
    private readonly NitroxId id = new();
    private readonly IPacketSender packetSender = Substitute.For<IPacketSender>();
    private readonly MissingEntities missingEntities;
    private readonly SimulationOwnership simulationOwnership;

    public MissingEntitiesTest()
    {
        IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation((SessionId)(ushort)1));
        simulationOwnership = new SimulationOwnership(multiplayerSession, packetSender);
        missingEntities = new MissingEntities(simulationOwnership);
    }

    [TestMethod]
    public void MovedWithoutObject_StillMissingAfterTheWait_AskedOncePerInterval()
    {
        missingEntities.MovedWithoutObject(id, 10f, true);
        missingEntities.MovedWithoutObject(id, 10.5f, true);
        Asked().Should().Be(0);

        missingEntities.MovedWithoutObject(id, 11f, true);
        missingEntities.MovedWithoutObject(id, 12f, true);
        Asked().Should().Be(1);

        missingEntities.MovedWithoutObject(id, 16f, true);
        Asked().Should().Be(2);
    }

    [TestMethod]
    public void MovedWithoutObject_FoundOrSpawning_NotAsked()
    {
        missingEntities.MovedWithoutObject(id, 10f, true);
        missingEntities.Found(id);
        missingEntities.MovedWithoutObject(id, 11f, true);
        missingEntities.MovedWithoutObject(id, 11.5f, false);
        Asked().Should().Be(0);

        missingEntities.MovedWithoutObject(id, 12f, true);
        Asked().Should().Be(1);
    }

    [TestMethod]
    public void CheckHeldLocks_LockWithoutObject_GivenBackOnce()
    {
        simulationOwnership.SimulateEntity(id, SimulationLockType.TRANSIENT);

        missingEntities.CheckHeldLocks(10f, true, _ => false);
        missingEntities.CheckHeldLocks(10f + MissingEntities.CHECK_INTERVAL, true, _ => false);

        Asked().Should().Be(1);
        simulationOwnership.HasAnyLockType(id).Should().BeFalse();
    }

    [TestMethod]
    public void CheckHeldLocks_ObjectHereOrOnItsWayOrExclusive_Kept()
    {
        NitroxId awaited = new();
        NitroxId piloted = new();
        simulationOwnership.SimulateEntity(id, SimulationLockType.TRANSIENT);
        simulationOwnership.SimulateEntity(awaited, SimulationLockType.TRANSIENT);
        simulationOwnership.RegisterNewerSimulation(awaited, new SimulatedEntity(awaited, (SessionId)(ushort)1, true, SimulationLockType.TRANSIENT));
        simulationOwnership.SimulateEntity(piloted, SimulationLockType.EXCLUSIVE);

        missingEntities.CheckHeldLocks(10f, false, _ => false);
        missingEntities.CheckHeldLocks(20f, true, held => held == id);

        packetSender.ReceivedCalls().Should().BeEmpty();
    }

    private int Asked() => packetSender.ReceivedCalls().Count(call => call.GetArguments()[0] is SimulationOwnershipRelease release && release.Id == id);
}

using System.Threading.Tasks;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.Packets.Processors;
using NitroxClient.GameLogic;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     What the client that simulates a Stalker does about the lock of a camera the Stalker goes for, with a Stalker
///     that needs no game.
/// </summary>
[TestClass]
public sealed class StalkerCameraGrabsTest
{
    private static readonly SessionId localSession = (SessionId)(ushort)1;

    private readonly IPacketSender packetSender = Substitute.For<IPacketSender>();
    private readonly NitroxId cameraId = new();
    private readonly FakeStalker stalker = new();
    private readonly IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
    private readonly SimulationOwnership simulationOwnership;
    private readonly MapRoomCameras cameras;
    private readonly StalkerCameraGrabs grabs;

    public StalkerCameraGrabsTest()
    {
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation(localSession));
        simulationOwnership = new SimulationOwnership(multiplayerSession, packetSender);
        cameras = new MapRoomCameras(packetSender, multiplayerSession, simulationOwnership, new ScannerRoomClientDiagnostics());
        grabs = new StalkerCameraGrabs(simulationOwnership, cameras);
    }

    [TestMethod]
    public void StalkerWaitsForTheCamerasLockAndPicksTheCameraUpWhenItIsGranted()
    {
        Assert.IsFalse(grabs.MayPickUp(stalker, cameraId));
        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE }, LockRequests());
        Assert.AreEqual(0, stalker.PickedUp);

        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);

        Assert.AreEqual(1, stalker.PickedUp);
        Assert.IsTrue(grabs.MayPickUp(stalker, cameraId), "With the lock the game is not held back again.");
        Assert.AreEqual(1, LockRequests().Length);
    }

    [TestMethod]
    public void StalkerForgetsACameraAPlayerControls()
    {
        Assert.IsFalse(grabs.MayPickUp(stalker, cameraId));

        // The lock is refused if a player controls the camera with it, and only then.
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, false, SimulationLockType.EXCLUSIVE);

        Assert.AreEqual((0, 1), (stalker.PickedUp, stalker.Forgotten));
        Assert.IsTrue(cameras.CanSelectForControl(cameraId), "A refusal says nothing about who controls the camera.");
    }

    [TestMethod]
    public void LockIsGivenBackIfTheStalkerWentForSomethingElseMeanwhile()
    {
        Assert.IsFalse(grabs.MayPickUp(stalker, cameraId));
        stalker.StillWantsTarget = false;

        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);

        Assert.AreEqual(0, stalker.PickedUp);
        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE, SimulationLockType.TRANSIENT }, LockRequests());
    }

    [TestMethod]
    public void StalkerThatDropsTheCameraGivesTheLockBack()
    {
        grabs.MayPickUp(stalker, cameraId);
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);

        grabs.Dropped(cameraId);
        grabs.Dropped(cameraId);

        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE, SimulationLockType.TRANSIENT }, LockRequests(), "Once: the lock of a camera no Stalker of this client carries is not this class's to give back.");
    }

    [TestMethod]
    public async Task StalkerLetsGoOfTheCameraWhenAPlayerTakesIt()
    {
        grabs.MayPickUp(stalker, cameraId);
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);
        SimulationOwnershipChangeProcessor processor = new(simulationOwnership, cameras, grabs, null!, null!);

        // The server gave the camera to a player who asked for it, and says so like for any entity.
        await processor.Process(null!, new SimulationOwnershipChange(cameraId, (SessionId)(ushort)2, SimulationLockType.EXCLUSIVE));

        Assert.AreEqual(1, stalker.Dropped);
        Assert.IsFalse(simulationOwnership.HasAnyLockType(cameraId));
        Assert.AreEqual(1, LockRequests().Length, "There is no lock left to give back.");
    }

    [TestMethod]
    public async Task ChangeOfOwnershipOfSomethingNoStalkerCarriesIsNothingToAStalker()
    {
        simulationOwnership.SimulateEntity(cameraId, SimulationLockType.TRANSIENT);
        SimulationOwnershipChangeProcessor processor = new(simulationOwnership, cameras, grabs, null!, null!);

        await processor.Process(null!, new SimulationOwnershipChange(cameraId, (SessionId)(ushort)2, SimulationLockType.EXCLUSIVE));

        Assert.AreEqual(0, stalker.Dropped);
    }

    [TestMethod]
    public void LockIsGivenBackWhenTheGameRefusesTheGrantedPickup()
    {
        stalker.RefusesPickUp = true;
        grabs.MayPickUp(stalker, cameraId);

        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);

        Assert.IsFalse(simulationOwnership.HasExclusiveLock(cameraId));
        Assert.IsFalse(simulationOwnership.IsCarriedByCreature(cameraId));
        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE, SimulationLockType.TRANSIENT }, LockRequests());
    }

    [TestMethod]
    public void StalkerUnloadedAfterTheSessionEndedDropsTheCameraWithoutAskingTheServer()
    {
        grabs.MayPickUp(stalker, cameraId);
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);
        // Quitting to the main menu: the session is cleared before the game unloads its creatures
        multiplayerSession.Reservation.Returns((MultiplayerSessionReservation)null!);

        grabs.Dropped(cameraId);

        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE }, LockRequests());
    }

    private SimulationLockType[] LockRequests() =>
        packetSender.ReceivedCalls().Select(call => call.GetArguments()[0]).OfType<SimulationOwnershipRequest>().Select(request => request.LockType).ToArray();

    private sealed class FakeStalker : StalkerCameraGrabs.IStalker
    {
        public int PickedUp { get; private set; }
        public int Dropped { get; private set; }
        public int Forgotten { get; private set; }
        public bool StillWantsTarget { get; set; } = true;
        public bool RefusesPickUp { get; set; }

        public bool PickUp()
        {
            PickedUp++;
            return !RefusesPickUp;
        }

        public void Drop() => Dropped++;

        public void ForgetTarget() => Forgotten++;
    }
}

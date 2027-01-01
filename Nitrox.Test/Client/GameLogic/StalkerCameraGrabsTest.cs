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
    private readonly StalkerCameraGrabs grabs;

    public StalkerCameraGrabsTest()
    {
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation(localSession));
        simulationOwnership = new SimulationOwnership(multiplayerSession, packetSender);
        grabs = new StalkerCameraGrabs(simulationOwnership);
    }

    [TestMethod]
    public void StalkerWaitsForTheCamerasLockAndPicksTheCameraUpWhenItIsGranted()
    {
        Assert.IsFalse(grabs.MayPickUp(stalker, cameraId));
        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE }, LockRequests());
        Assert.AreEqual(0, stalker.PickedUp);

        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);

        Assert.AreEqual(1, stalker.PickedUp);
        Assert.IsTrue(simulationOwnership.HasAnyLockType(cameraId));
        Assert.IsFalse(simulationOwnership.HasExclusiveLock(cameraId), "Any player may still take control of the camera.");
        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE, SimulationLockType.TRANSIENT }, LockRequests());
    }

    [TestMethod]
    public void StalkerAsksForTheLockOnceWhileItWaitsNextToTheCamera()
    {
        // The game tries to pick the camera up every frame while the Stalker is close to it
        grabs.MayPickUp(stalker, cameraId);
        grabs.MayPickUp(stalker, cameraId);

        Assert.AreEqual(1, LockRequests().Length);
    }

    [TestMethod]
    public void StalkerLeavesTheLockOfACameraTheLocalPlayerControls()
    {
        simulationOwnership.SimulateEntity(cameraId, SimulationLockType.EXCLUSIVE);

        Assert.IsTrue(grabs.MayPickUp(stalker, cameraId));
        grabs.Dropped(cameraId);

        Assert.IsTrue(simulationOwnership.HasExclusiveLock(cameraId));
        Assert.AreEqual(0, LockRequests().Length);
    }

    [TestMethod]
    public void StalkerForgetsACameraAPlayerControls()
    {
        Assert.IsFalse(grabs.MayPickUp(stalker, cameraId));

        // The lock is refused if a player controls the camera with it, and only then.
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, false, SimulationLockType.EXCLUSIVE);

        Assert.AreEqual((0, 1), (stalker.PickedUp, stalker.Forgotten));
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
    public void StalkerThatDroppedTheCameraHasNothingToDropWhenAPlayerTakesItLater()
    {
        grabs.MayPickUp(stalker, cameraId);
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);

        grabs.Dropped(cameraId);
        grabs.LockLost(cameraId);

        Assert.AreEqual(0, stalker.Dropped);
    }

    [TestMethod]
    public async Task StalkerLetsGoOfTheCameraWhenAPlayerTakesIt()
    {
        grabs.MayPickUp(stalker, cameraId);
        simulationOwnership.ReceivedSimulationLockResponse(cameraId, true, SimulationLockType.EXCLUSIVE);
        SimulationOwnershipChangeProcessor processor = new(simulationOwnership, grabs, null!, null!, new StalkerShinyGrabs(simulationOwnership, grabs), null!);

        // The server gave the camera to a player who asked for it, and says so like for any entity.
        await processor.Process(null!, new SimulationOwnershipChange(cameraId, (SessionId)(ushort)2, SimulationLockType.EXCLUSIVE));

        Assert.AreEqual(1, stalker.Dropped);
        Assert.IsFalse(simulationOwnership.HasAnyLockType(cameraId));
    }

    [TestMethod]
    public async Task ChangeOfOwnershipOfSomethingNoStalkerCarriesIsNothingToAStalker()
    {
        simulationOwnership.SimulateEntity(cameraId, SimulationLockType.TRANSIENT);
        SimulationOwnershipChangeProcessor processor = new(simulationOwnership, grabs, null!, null!, new StalkerShinyGrabs(simulationOwnership, grabs), null!);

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
        CollectionAssert.AreEqual(new[] { SimulationLockType.EXCLUSIVE, SimulationLockType.TRANSIENT }, LockRequests());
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

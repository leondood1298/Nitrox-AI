using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.GameLogic.PlayerAnimation;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.GameLogic;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class VehicleMovementsPacketProcessorTest
{
    private static readonly NitroxId vehicleAId = new("00000000-0000-0000-0000-000000000201");
    private static readonly NitroxId vehicleBId = new("00000000-0000-0000-0000-000000000202");
    private static readonly NitroxId vehicleCId = new("00000000-0000-0000-0000-000000000203");
    private static readonly NitroxId[] vehicleIds = [vehicleAId, vehicleBId, vehicleCId];

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(1, true)]
    [DataRow(VehicleMovementsPacketProcessor.MAX_MOVEMENTS_PER_PACKET, true)]
    [DataRow(VehicleMovementsPacketProcessor.MAX_MOVEMENTS_PER_PACKET + 1, false)]
    public void MovementBatchCountIsBounded(int count, bool expected)
    {
        Assert.AreEqual(expected, VehicleMovementsPacketProcessor.IsValidMovementCount(count));
    }

    [TestMethod]
    public void MovementRealTimeMustFitNonnegativeFiniteFloatRange()
    {
        Assert.IsTrue(VehicleMovementsPacketProcessor.IsValidRealTime(0d));
        Assert.IsTrue(VehicleMovementsPacketProcessor.IsValidRealTime(float.MaxValue));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsValidRealTime(-double.Epsilon));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsValidRealTime(float.MinValue));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsValidRealTime(double.MinValue));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsValidRealTime(double.MaxValue));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsValidRealTime(double.NaN));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsValidRealTime(double.PositiveInfinity));
    }

    [TestMethod]
    public void MovementValidationRejectsNonFiniteAndDegenerateTransforms()
    {
        NitroxId id = vehicleAId;
        Assert.IsTrue(VehicleMovementsPacketProcessor.IsFiniteMovement(
            new SimpleMovementData(id, new NitroxVector3(1f, 2f, 3f), NitroxQuaternion.Identity)));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsFiniteMovement(
            new SimpleMovementData(id, new NitroxVector3(float.NaN, 2f, 3f), NitroxQuaternion.Identity)));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsFiniteMovement(
            new SimpleMovementData(id, new NitroxVector3(1f, 2f, 3f), new NitroxQuaternion(0f, 0f, 0f, 0f))));
        Assert.IsFalse(VehicleMovementsPacketProcessor.IsFiniteMovement(
            new ExosuitMovementData(id, new NitroxVector3(1f, 2f, 3f), NitroxQuaternion.Identity,
                new NitroxVector3(float.PositiveInfinity, 0f, 0f), NitroxVector3.Zero, 0, 0, false, true)));
    }

    [TestMethod]
    public async Task UnauthorizedMovementCannotMutateOrRebroadcast()
    {
        MovementScenario test = new();
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleAId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        SimpleMovementData movement = CreateMovement(vehicleAId, 1f);

        await test.Processor.Process(
            test.Scenario.Context(test.Scenario.PlayerB),
            new VehicleMovements([movement], 10d));

        AssertCanonicalTransform(test.Entity(vehicleAId), NitroxVector3.Zero, NitroxQuaternion.Identity);
        Assert.AreEqual(0, test.Forwarded().Count);
    }

    [TestMethod]
    public async Task MixedBatchForwardsOnlyOwnedEntriesInOriginalOrder()
    {
        MovementScenario test = new();
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleAId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleBId, test.Scenario.PlayerB, SimulationLockType.EXCLUSIVE));
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleCId, test.Scenario.PlayerA, SimulationLockType.TRANSIENT));
        SimpleMovementData ownedA = CreateMovement(vehicleAId, 1f);
        SimpleMovementData foreignB = CreateMovement(vehicleBId, 2f);
        SimpleMovementData ownedC = CreateMovement(vehicleCId, 3f);
        VehicleMovements request = new([ownedA, foreignB, ownedC], 42.5d);

        await test.Processor.Process(test.Scenario.Context(test.Scenario.PlayerA), request);

        VehicleMovements forwarded = test.Forwarded().Single();
        Assert.AreEqual(42.5d, forwarded.RealTime);
        CollectionAssert.AreEqual(
            new[] { vehicleAId, vehicleCId },
            forwarded.Data.Select(movement => movement.Id).ToArray());
        Assert.AreSame(ownedA, forwarded.Data[0]);
        Assert.AreSame(ownedC, forwarded.Data[1]);
        Assert.AreEqual(3, request.Data.Count, "Sanitization must not mutate the received packet list.");
        AssertCanonicalTransform(test.Entity(vehicleAId), ownedA.Position, ownedA.Rotation);
        AssertCanonicalTransform(test.Entity(vehicleBId), NitroxVector3.Zero, NitroxQuaternion.Identity);
        AssertCanonicalTransform(test.Entity(vehicleCId), ownedC.Position, ownedC.Rotation);
    }

    [TestMethod]
    public async Task MalformedEntriesCannotMutateOrRebroadcast()
    {
        MovementScenario test = new();
        foreach (NitroxId vehicleId in vehicleIds)
        {
            Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        }
        List<MovementData> malformed =
        [
            new SimpleMovementData(vehicleAId, new NitroxVector3(float.NaN, 0f, 0f), NitroxQuaternion.Identity),
            new SimpleMovementData(vehicleBId, NitroxVector3.Zero, new NitroxQuaternion(0f, 0f, 0f, float.NegativeInfinity)),
            new ExosuitMovementData(vehicleCId, NitroxVector3.Zero, NitroxQuaternion.Identity,
                new NitroxVector3(float.PositiveInfinity, 0f, 0f), NitroxVector3.Zero, 0, 0, false, true),
            new SimpleMovementData(vehicleAId, NitroxVector3.Zero, new NitroxQuaternion(0f, 0f, 0f, 0f))
        ];

        await test.Processor.Process(
            test.Scenario.Context(test.Scenario.PlayerA),
            new VehicleMovements(malformed, 1d));

        foreach (NitroxId vehicleId in vehicleIds)
        {
            AssertCanonicalTransform(test.Entity(vehicleId), NitroxVector3.Zero, NitroxQuaternion.Identity);
        }
        Assert.AreEqual(0, test.Forwarded().Count);
    }

    [TestMethod]
    public async Task EmptyOversizedAndOutOfRangeTimeBatchesAreRejectedAtomically()
    {
        MovementScenario test = new();
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleAId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        AuthProcessorContext context = test.Scenario.Context(test.Scenario.PlayerA);
        SimpleMovementData movement = CreateMovement(vehicleAId, 4f);
        List<MovementData> oversized = Enumerable.Range(0, VehicleMovementsPacketProcessor.MAX_MOVEMENTS_PER_PACKET + 1)
            .Select(index => (MovementData)CreateMovement(vehicleAId, index + 1f))
            .ToList();

        await test.Processor.Process(context, new VehicleMovements([], 1d));
        await test.Processor.Process(context, new VehicleMovements(oversized, 1d));
        await test.Processor.Process(context, new VehicleMovements([movement], double.NaN));
        await test.Processor.Process(context, new VehicleMovements([movement], double.PositiveInfinity));
        await test.Processor.Process(context, new VehicleMovements([movement], -1d));
        await test.Processor.Process(context, new VehicleMovements([movement], double.MinValue));
        await test.Processor.Process(context, new VehicleMovements([movement], double.MaxValue));

        AssertCanonicalTransform(test.Entity(vehicleAId), NitroxVector3.Zero, NitroxQuaternion.Identity);
        Assert.AreEqual(0, test.Forwarded().Count);
    }

    [TestMethod]
    public async Task OwnedExclusiveMovementIsAppliedAndForwarded()
    {
        MovementScenario test = new();
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleAId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        SimpleMovementData movement = CreateMovement(vehicleAId, 7f);

        await test.Processor.Process(
            test.Scenario.Context(test.Scenario.PlayerA),
            new VehicleMovements([movement], 1533d));

        VehicleMovements forwarded = test.Forwarded().Single();
        Assert.AreEqual(1, forwarded.Data.Count);
        Assert.AreSame(movement, forwarded.Data[0]);
        Assert.AreEqual(1533d, forwarded.RealTime);
        AssertCanonicalTransform(test.Entity(vehicleAId), movement.Position, movement.Rotation);
    }

    [TestMethod]
    public async Task OwnershipCannotBeRevokedUntilAcceptedMovementIsQueued()
    {
        MovementScenario test = new();
        NitroxId vehicleId = vehicleAId;
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        using ManualResetEventSlim sendEntered = new();
        using ManualResetEventSlim continueSend = new();
        test.Scenario.PacketSender.When(sender => sender.SendPacketToOthersAsync(Arg.Any<VehicleMovements>(), Arg.Any<SessionId>())).Do(_ =>
        {
            sendEntered.Set();
            continueSend.Wait(TimeSpan.FromSeconds(5));
        });

        Task movement = Task.Run(() => test.Processor.Process(
            test.Scenario.Context(test.Scenario.PlayerA),
            new VehicleMovements([CreateMovement(vehicleId, 9f)], 10d)));
        Assert.IsTrue(sendEntered.Wait(TimeSpan.FromSeconds(5)), "Movement did not reach the packet enqueue boundary.");

        Task<bool> revoke = Task.Run(() => test.Scenario.Ownership.RevokeOwnerOfId(vehicleId));
        try
        {
            Task first = await Task.WhenAny(revoke, Task.Delay(100));
            Assert.AreNotSame(revoke, first, "Revocation overtook an accepted movement that was not yet queued.");
        }
        finally
        {
            continueSend.Set();
        }

        await movement.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsTrue(await revoke.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.AreEqual(1, test.Forwarded().Count);
    }

    [TestMethod]
    public async Task DrivenMovementFromLockOwnerIsRelayedBeforePilotModeIsRegistered()
    {
        // A client reports driven movement as soon as it is piloting locally, which can be a moment before the
        // server has processed its pilot-mode packet. The vehicle must keep moving for everyone else meanwhile.
        MovementScenario test = new();
        NitroxId vehicleId = vehicleAId;
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        DrivenVehicleMovementData movement = new(vehicleId, new NitroxVector3(8f, 9f, 10f), NitroxQuaternion.Identity, 0, 0, true);
        NitroxVector3 playerPositionBefore = test.Scenario.PlayerA.Position;

        await test.Processor.Process(
            test.Scenario.Context(test.Scenario.PlayerA),
            new VehicleMovements([movement], 1d));

        Assert.AreEqual(1, test.Forwarded().Count);
        AssertCanonicalTransform(test.Entity(vehicleId), movement.Position, movement.Rotation);
        Assert.AreEqual(playerPositionBefore, test.Scenario.PlayerA.Position,
            "Only a registered pilot's own position follows the vehicle.");
    }

    [TestMethod]
    public async Task DrivenMovementFromRegisteredPilotAlsoMovesThePlayer()
    {
        MovementScenario test = new();
        NitroxId vehicleId = vehicleAId;
        Assert.IsTrue(test.Scenario.Ownership.TryAcquire(vehicleId, test.Scenario.PlayerA, SimulationLockType.EXCLUSIVE));
        DrivenVehicleMovementData movement = new(vehicleId, new NitroxVector3(8f, 9f, 10f), NitroxQuaternion.Identity, 0, 0, true);
        test.Scenario.PlayerA.PlayerContext = CreatePlayerContext(test.Scenario.PlayerA, vehicleId);

        await test.Processor.Process(
            test.Scenario.Context(test.Scenario.PlayerA),
            new VehicleMovements([movement], 2d));

        Assert.AreEqual(1, test.Forwarded().Count);
        AssertCanonicalTransform(test.Entity(vehicleId), movement.Position, movement.Rotation);
        // Kept above the vehicle: a pilot who leaves or is on the server when it stops comes back beside the vehicle,
        // not inside its hull without being seated
        Assert.AreEqual(new NitroxVector3(8f, 9f + VehiclePilotPosition.HEIGHT_ABOVE_VEHICLE, 10f), test.Scenario.PlayerA.Position);
        Assert.AreEqual(movement.Rotation, test.Scenario.PlayerA.Rotation);
    }

    private static SimpleMovementData CreateMovement(NitroxId id, float offset) => new(
        id,
        new NitroxVector3(offset, offset + 0.25f, offset + 0.5f),
        NitroxQuaternion.Identity);

    private static PlayerContext CreatePlayerContext(Nitrox.Server.Subnautica.Models.Player player, NitroxId drivingVehicle) => new(
        player.Name,
        player.SessionId,
        player.GameObjectId,
        false,
        new PlayerSettings(new NitroxColor(0.1f, 0.2f, 0.3f)),
        false,
        player.GameMode,
        drivingVehicle,
        IntroCinematicMode.NONE,
        new PlayerAnimation(AnimChangeType.UNDERWATER, AnimChangeState.OFF));

    private static void AssertCanonicalTransform(WorldEntity entity, NitroxVector3 position, NitroxQuaternion rotation)
    {
        Assert.AreEqual(position, entity.Transform.Position);
        Assert.AreEqual(rotation, entity.Transform.Rotation);
    }

    private sealed class MovementScenario
    {
        internal ServerScenarioFixture Scenario { get; } = new();
        internal VehicleMovementsPacketProcessor Processor { get; }

        internal MovementScenario()
        {
            foreach (NitroxId vehicleId in vehicleIds)
            {
                Scenario.EntityRegistry.AddEntity(new GlobalRootEntity(new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL,
                    "seamoth-class-id", true, vehicleId, new NitroxTechType("Seamoth"), null, null, []));
            }
            Processor = new(Scenario.EntityRegistry, Scenario.Ownership, NullLogger<VehicleMovementsPacketProcessor>.Instance, Scenario.EntitySimulation, new VehicleDockingTimes(TimeProvider.System));
        }

        internal WorldEntity Entity(NitroxId id)
        {
            Assert.IsTrue(Scenario.EntityRegistry.TryGetEntityById(id, out WorldEntity entity));
            return entity;
        }

        /// <summary>
        ///     The movement the processor passed on, which it does to the other players and to nobody else.
        /// </summary>
        internal List<VehicleMovements> Forwarded()
        {
            List<VehicleMovements> toOthers = Scenario.SentToOthers<VehicleMovements>();
            Assert.AreEqual(toOthers.Count, Scenario.Sent<VehicleMovements>().Count, "Movement is passed on to the other players only.");
            return toOthers;
        }
    }
}

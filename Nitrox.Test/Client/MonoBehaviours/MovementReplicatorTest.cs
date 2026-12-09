using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.MonoBehaviours;

namespace Nitrox.Test.Client.MonoBehaviours;

/// <summary>
///     Where a copy of a vehicle that follows another player's movement is put each frame.
/// </summary>
[TestClass]
public sealed class MovementReplicatorTest
{
    private static readonly NitroxId vehicleId = new();

    [TestMethod]
    public void CopyEndsExactlyAtTheLastPlaceReceivedWhenNothingFollows()
    {
        // A Prawn Suit falls and freezes: the last snapshot is the place it froze at
        ExpandableRingBuffer<MovementReplicator.Snapshot> buffer = [Snapshot(-50f, 1.0f), Snapshot(-55.7f, 1.1f), Snapshot(-61.1f, 1.2f)];

        Assert.AreEqual(MovementReplicator.StepResult.INTERPOLATE, MovementReplicator.Step(buffer, 1.15f, out _, out _, out _));
        Assert.AreEqual(MovementReplicator.StepResult.REST, MovementReplicator.Step(buffer, 1.25f, out MovementReplicator.Snapshot rest, out _, out _));

        Assert.AreEqual(-61.1f, rest.Data.Position.Y);
    }

    [TestMethod]
    public void CopyStillEndsAtTheLastPlaceAfterAFrameLongerThanTheSnapshotsLive()
    {
        ExpandableRingBuffer<MovementReplicator.Snapshot> buffer = [Snapshot(-55.7f, 1.0f), Snapshot(-61.1f, 1.1f)];

        MovementReplicator.StepResult result = MovementReplicator.Step(buffer, 1.1f + MovementReplicator.SNAPSHOT_EXPIRATION_TIME + 1f, out MovementReplicator.Snapshot rest, out _, out _);

        Assert.AreEqual(MovementReplicator.StepResult.REST, result);
        Assert.AreEqual(-61.1f, rest.Data.Position.Y);
        Assert.AreEqual(0, buffer.Count);
    }

    [TestMethod]
    public void CopyWaitsForASnapshotThatIsNotDueYetAndInterpolatesBetweenDueOnes()
    {
        ExpandableRingBuffer<MovementReplicator.Snapshot> buffer = [Snapshot(-10f, 2f), Snapshot(-20f, 3f)];

        Assert.AreEqual(MovementReplicator.StepResult.NOTHING, MovementReplicator.Step(buffer, 1.5f, out _, out _, out _));
        Assert.AreEqual(MovementReplicator.StepResult.INTERPOLATE, MovementReplicator.Step(buffer, 2.5f, out _, out _, out float t));
        Assert.AreEqual(0.5f, t, 0.0001f);
    }

    [TestMethod]
    public void CopyMovesEveryFrameInAWorldPlayedForHundredsOfHours()
    {
        // 300 hours of active time: a float only resolves 0.125 s there
        const double worldTime = 1_080_000d;
        ExpandableRingBuffer<MovementReplicator.Snapshot> buffer = [Snapshot(-10f, worldTime), Snapshot(-20f, worldTime + 0.1)];

        MovementReplicator.Step(buffer, worldTime + 0.01, out _, out _, out float t);

        Assert.AreEqual(0.1f, t, 0.0001f);
    }

    private static MovementReplicator.Snapshot Snapshot(float y, double time) =>
        new(new SimpleMovementData(vehicleId, new NitroxVector3(0f, y, 0f), NitroxQuaternion.Identity), time);
}

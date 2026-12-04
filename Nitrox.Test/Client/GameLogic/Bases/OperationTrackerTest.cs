using NitroxClient.GameLogic.Bases;

namespace Nitrox.Test.Client.GameLogic.Bases;

[TestClass]
public sealed class OperationTrackerTest
{
    [TestMethod]
    public void OperationInTheSnapshotIsAlreadyApplied()
    {
        OperationTracker tracker = new();
        tracker.ApplySnapshot(5);

        Assert.IsTrue(tracker.IsAlreadyApplied(4));
        Assert.IsTrue(tracker.IsAlreadyApplied(5));
        Assert.IsFalse(tracker.IsAlreadyApplied(6));
    }

    [TestMethod]
    public void NothingIsAppliedToAnUnknownBase()
    {
        Assert.IsFalse(new OperationTracker().IsAlreadyApplied(0));
    }

    /// <summary>
    ///     Taking the resync snapshot of a refused operation has to clear the desync, or the player could never build there again.
    /// </summary>
    [TestMethod]
    public void SnapshotAtTheKnownOperationClearsTheDesync()
    {
        OperationTracker tracker = new() { LastOperationId = 7, FailedOperations = 1 };
        Assert.IsTrue(tracker.IsDesynced());

        tracker.ApplySnapshot(7);

        Assert.IsFalse(tracker.IsDesynced());
        Assert.AreEqual(7, tracker.LastOperationId);
    }

    [TestMethod]
    public void OlderSnapshotDoesNotUndoNewerOperations()
    {
        OperationTracker tracker = new();
        tracker.ApplySnapshot(3);
        tracker.RegisterOperation(4);

        tracker.ApplySnapshot(3);

        Assert.AreEqual(4, tracker.LastOperationId);
    }
}

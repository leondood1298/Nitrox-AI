using NitroxPatcher.Patches.Dynamic;

namespace Nitrox.Test.Patcher.Patches.Dynamic;

[TestClass]
public sealed class DockedVehicleHandTarget_OnHandClick_PatchTest
{
    [TestMethod]
    [DataRow(true, false, true, true, DisplayName = "The game ignored the click: the lock taken for it goes back")]
    [DataRow(true, true, true, false, DisplayName = "The game started the undocking: the lock is kept for it")]
    [DataRow(false, false, true, false, DisplayName = "The click waits for the server's answer: nothing to give back yet")]
    [DataRow(true, false, false, false, DisplayName = "No exclusive lock is held: nothing to give back")]
    public void GivesTheLockBackOnlyForAClickTheGameIgnored(bool gameHandledClick, bool undockingStarted, bool hasExclusiveLock, bool expected)
    {
        Assert.AreEqual(expected, DockedVehicleHandTarget_OnHandClick_Patch.ShouldGiveLockBack(gameHandledClick, undockingStarted, hasExclusiveLock));
    }
}

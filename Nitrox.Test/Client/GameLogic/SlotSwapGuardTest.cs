using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class SlotSwapGuardTest
{
    [TestMethod]
    public void AnItemAnotherPlayerPutInAMomentAgoIsNotSwappedOut()
    {
        // fbase1 C10: A's battery reached B's game 0.16 s before B's drop on the same slot
        SlotSwapGuard.RefusesSwap(100f, 100.16f).Should().BeTrue();
    }

    [TestMethod]
    public void AnItemThatHasBeenInTheSlotForAWhileIsSwappedAsInTheGame()
    {
        SlotSwapGuard.RefusesSwap(100f, 100f + SlotSwapGuard.SWAP_GUARD_SECONDS).Should().BeFalse();
        SlotSwapGuard.RefusesSwap(100f, 160f).Should().BeFalse();
    }

    [TestMethod]
    public void AnItemThatDidNotComeFromAnotherPlayerIsSwappedAsInTheGame()
    {
        SlotSwapGuard.RefusesSwap(null, 100f).Should().BeFalse();
    }

    [TestMethod]
    public void AClockFromAnEarlierSessionDoesNotRefuse()
    {
        SlotSwapGuard.RefusesSwap(500f, 20f).Should().BeFalse();
    }
}

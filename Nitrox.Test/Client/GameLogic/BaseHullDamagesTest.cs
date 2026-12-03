using NitroxClient.GameLogic;
using static NitroxClient.GameLogic.BaseHullDamages;
using HitSource = NitroxClient.GameLogic.CreatureHealthManager.HitSource;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class BaseHullDamagesTest
{
    [TestMethod]
    public void AHitOnlyThisGameDealsCountsHereWhoeverHoldsTheBase()
    {
        // fbase1 H7b: A's hit on a cell of the base B held stayed in A's game
        CountsHere(false, HitSource.Local).Should().BeTrue();
        CountsHere(true, HitSource.Local).Should().BeTrue();
    }

    [TestMethod]
    public void AHitEveryGameDealsCountsOnlyInTheHoldersGame()
    {
        CountsHere(true, HitSource.World).Should().BeTrue();
        CountsHere(false, HitSource.World).Should().BeFalse();
    }

    [TestMethod]
    public void AHitOfACopyIsLeftToTheGameThatSimulatesTheDealer()
    {
        CountsHere(true, HitSource.RemoteCopy).Should().BeFalse();
        CountsHere(false, HitSource.RemoteCopy).Should().BeFalse();
    }
}

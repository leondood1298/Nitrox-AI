using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class SealedCutsTest
{
    private const float MAX = 450f;

    [TestMethod]
    public void AGamesOwnCutIsAppliedInFullWhileFarFromOpen()
    {
        SealedCuts.LocalCut(100f, MAX, 0.4f, false).Should().Be(0.4f);
    }

    [TestMethod]
    public void AGamesOwnCutStopsJustShortOfOpenUntilTheServerSaysSo()
    {
        float cut = SealedCuts.LocalCut(449.8f, MAX, 0.4f, false);

        (449.8f + cut).Should().BeApproximately(MAX - SealedCuts.OPEN_MARGIN, 0.0001f);
        SealedCuts.LocalCut(MAX - SealedCuts.OPEN_MARGIN, MAX, 0.4f, false).Should().Be(0f);
    }

    [TestMethod]
    public void TheCutThatOpensOnTheServersWordIsAppliedInFull()
    {
        SealedCuts.LocalCut(MAX - SealedCuts.OPEN_MARGIN, MAX, MAX, true).Should().Be(MAX);
    }

    [TestMethod]
    public void AnotherPlayersCutIsAddedToThisGamesCopy()
    {
        SealedCuts.AmountWithRemoteCut(100f, MAX, 5f).Should().Be(105f);
    }

    [TestMethod]
    public void AnotherPlayersCutNeitherOpensNorTakesBack()
    {
        SealedCuts.AmountWithRemoteCut(448f, MAX, 25f).Should().Be(MAX - SealedCuts.OPEN_MARGIN);
        SealedCuts.AmountWithRemoteCut(100f, MAX, -5f).Should().Be(100f);
    }
}

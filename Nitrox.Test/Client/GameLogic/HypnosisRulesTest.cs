using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class HypnosisRulesTest
{
    private readonly NitroxId playerB = new();
    private readonly NitroxId playerC = new();

    [TestMethod]
    public void TakingAnotherPlayerTellsThemItStarts()
    {
        HypnosisRules.Messages(null, playerB).Should().Be((false, true));
    }

    [TestMethod]
    public void AMesmerGivingUpTellsThePlayerItHeldThatItIsOver()
    {
        // Evaluate clears the target before StopPerform: the end is told on that first clearing
        HypnosisRules.Messages(playerB, null).Should().Be((true, false));
    }

    [TestMethod]
    public void ClearingAnAlreadyClearedTargetTellsNothing()
    {
        HypnosisRules.Messages(null, null).Should().Be((false, false));
    }

    [TestMethod]
    public void SettingTheSamePlayerAgainTellsNothing()
    {
        HypnosisRules.Messages(playerB, new NitroxId(playerB.ToString())).Should().Be((false, false));
    }

    [TestMethod]
    public void SwitchingToAnotherPlayerEndsForTheFirstAndStartsForTheSecond()
    {
        HypnosisRules.Messages(playerB, playerC).Should().Be((true, true));
    }
}

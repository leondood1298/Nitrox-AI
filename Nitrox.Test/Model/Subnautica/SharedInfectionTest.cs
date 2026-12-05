using System.Collections.Generic;
using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Test.Model.Subnautica;

[TestClass]
public sealed class SharedInfectionTest
{
    private const float STARTING_AMOUNT = 0.1f;

    [TestMethod]
    public void ANewWorld_GivesEveryPlayerTheStartingInfectionUnrevealed()
    {
        HashSet<string> goals = [];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(STARTING_AMOUNT);
        SharedInfection.IsRevealed(goals.Contains).Should().BeFalse();
    }

    [TestMethod]
    [DataRow("Infection_Progress1", 0.25f)]
    [DataRow("Infection_Progress2", 0.5f)]
    [DataRow("Infection_Progress3", 0.75f)]
    [DataRow("Infection_Progress4", 1f)]
    public void EachStage_GivesTheAmountTheGameRaisesThePlayerTo(string stageGoal, float expectedAmount)
    {
        HashSet<string> goals = [stageGoal];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(expectedAmount);
    }

    [TestMethod]
    public void StagesReachedOutOfOrder_GiveTheHighest()
    {
        // The stages are biome and location goals, so a player can reach the third before the second
        HashSet<string> goals = ["Infection_Progress1", "Infection_Progress3"];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(0.75f);
    }

    [TestMethod]
    public void TheLastStage_IsNotRevealedUntilTheSelfScan()
    {
        HashSet<string> goals = ["Infection_Progress1", "Infection_Progress2", "Infection_Progress3", "Infection_Progress4"];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(1f);
        SharedInfection.IsRevealed(goals.Contains).Should().BeFalse();
    }

    [TestMethod]
    public void TheSelfScanThatRevealsTheHand_RevealsItForEveryPlayerAtFullInfection()
    {
        HashSet<string> goals = ["Infection_Progress4", "SelfScan4"];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(1f);
        SharedInfection.IsRevealed(goals.Contains).Should().BeTrue();
    }

    [TestMethod]
    public void TheCure_RemovesTheInfectionAndKeepsTheReveal()
    {
        HashSet<string> goals = ["Infection_Progress4", "SelfScan4", "Infection_Progress5"];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(0f);
        SharedInfection.IsRevealed(goals.Contains).Should().BeTrue();
    }

    [TestMethod]
    public void TheCure_WinsOverEveryStage()
    {
        HashSet<string> goals = ["Infection_Progress1", "Infection_Progress5"];

        SharedInfection.GetAmount(goals.Contains, STARTING_AMOUNT).Should().Be(0f);
    }

    [TestMethod]
    public void AWorldWhosePlayersStartHealthy_StaysHealthyThroughTheStages()
    {
        // InfectedMixin.IncreaseInfectedAmount leaves a player at 0 alone
        HashSet<string> goals = ["Infection_Progress1", "Infection_Progress2"];

        SharedInfection.GetAmount(goals.Contains, 0f).Should().Be(0f);
    }

    [TestMethod]
    public void AStartingAmountAboveAStage_IsKept()
    {
        HashSet<string> goals = ["Infection_Progress1"];

        SharedInfection.GetAmount(goals.Contains, 0.4f).Should().Be(0.4f);
    }

    [TestMethod]
    public void AStartingAmountAboveOne_IsClampedLikeTheGameDoes()
    {
        HashSet<string> goals = [];

        SharedInfection.GetAmount(goals.Contains, 3f).Should().Be(1f);
    }
}

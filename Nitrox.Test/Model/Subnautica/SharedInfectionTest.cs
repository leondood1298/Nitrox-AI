using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Test.Model.Subnautica;

[TestClass]
public sealed class SharedInfectionTest
{
    private const float START = 0.1f;

    public static IEnumerable<object[]> Stories =>
    [
        [new string[] { }, START, START, false],
        [new[] { "Infection_Progress1" }, START, 0.25f, false],
        [new[] { "Infection_Progress2" }, START, 0.5f, false],
        // The stages are biome and location goals, so a player can reach the third before the second
        [new[] { "Infection_Progress1", "Infection_Progress3" }, START, 0.75f, false],
        [new[] { "Infection_Progress1", "Infection_Progress4" }, START, 1f, false],
        // Revealed by the self scan, also after the cure, which wins over every stage
        [new[] { "Infection_Progress4", "SelfScan4" }, START, 1f, true],
        [new[] { "Infection_Progress4", "SelfScan4", "Infection_Progress5" }, START, 0f, true],
        // InfectedMixin.IncreaseInfectedAmount leaves a player at 0 alone and stops at 1
        [new[] { "Infection_Progress1" }, 0f, 0f, false],
        [new[] { "Infection_Progress1" }, 0.4f, 0.4f, false],
        [new string[] { }, 3f, 1f, false]
    ];

    [TestMethod]
    [DynamicData(nameof(Stories))]
    public void EveryPlayerHasTheInfectionTheStoryHasReached(string[] completedGoals, float startingAmount, float expectedAmount, bool expectedRevealed)
    {
        HashSet<string> goals = [.. completedGoals];

        SharedInfection.GetAmount(goals.Contains, startingAmount).Should().Be(expectedAmount);
        SharedInfection.IsRevealed(goals.Contains).Should().Be(expectedRevealed);
    }
}

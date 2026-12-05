using System;

namespace Nitrox.Model.Subnautica.Helper;

/// <summary>
///     Every player has the infection the shared story has reached; only story goals change it in the game
///     (StoryGoalCustomEventHandler.NotifyGoalComplete, through InfectedMixin.IncreaseInfectedAmount).
/// </summary>
public static class SharedInfection
{
    public const string CURED_GOAL = "Infection_Progress5";

    // NotifyGoalComplete invokes TriggerSickAnim 14 s later, which sets REVEALED_AMOUNT
    public const string REVEAL_GOAL = "SelfScan4";

    public const float REVEALED_AMOUNT = 1f;

    public static readonly (string Goal, float Amount)[] Stages =
    [
        ("Infection_Progress1", 0.25f),
        ("Infection_Progress2", 0.5f),
        ("Infection_Progress3", 0.75f),
        ("Infection_Progress4", 1f)
    ];

    public static float GetAmount(Func<string, bool> isGoalComplete, float startingAmount)
    {
        if (isGoalComplete(CURED_GOAL))
        {
            return 0f;
        }
        if (isGoalComplete(REVEAL_GOAL))
        {
            return REVEALED_AMOUNT;
        }
        // IncreaseInfectedAmount does nothing to a player who is not infected
        if (startingAmount <= 0f)
        {
            return 0f;
        }

        float amount = Math.Min(startingAmount, 1f);
        foreach ((string goal, float stageAmount) in Stages)
        {
            if (isGoalComplete(goal))
            {
                amount = Math.Max(amount, stageAmount);
            }
        }
        return amount;
    }

    // Player.infectionRevealed; stays true after the cure, as in the game
    public static bool IsRevealed(Func<string, bool> isGoalComplete)
    {
        return isGoalComplete(REVEAL_GOAL);
    }
}

using System;

namespace Nitrox.Model.Subnautica.Helper;

/// <summary>
///     The player's infection is one state for the whole world, as the story was written for one player: every player has
///     the infection the story has reached, also a player who was offline when a stage happened or who joins later.
/// </summary>
/// <remarks>
///     In the game only the story changes the player's infection (Survival.Use's cure is unreachable, peepers heal
///     creatures only), so the state follows from the shared story goals alone:<br />
///     - Player.Start gives a new player its starting infection (0.1; the server's DefaultInfectionValue)<br />
///     - StoryGoalCustomEventHandler.NotifyGoalComplete raises it with InfectedMixin.IncreaseInfectedAmount when a stage
///     goal completes, which keeps the higher value and leaves a healthy (0) player healthy<br />
///     - SelfScan4 (the self-scan above 0.8) sets it to 1 and reveals the infection on the hand 14 s later
///     (TriggerSickAnim)<br />
///     - Infection_Progress5 (the cure) removes it for good: IncreaseInfectedAmount never raises 0 again.
/// </remarks>
public static class SharedInfection
{
    public const string CURED_GOAL = "Infection_Progress5";

    /// <summary>
    ///     The self-scan result that leads to the hand reveal (StoryGoalCustomEventHandler.NotifyGoalComplete invokes
    ///     TriggerSickAnim 14 s later).
    /// </summary>
    public const string REVEAL_GOAL = "SelfScan4";

    /// <summary>
    ///     What TriggerSickAnim sets before the reveal.
    /// </summary>
    public const float REVEALED_AMOUNT = 1f;

    /// <summary>
    ///     The stage goals and the infection each raises the player to (StoryGoalCustomEventHandler.NotifyGoalComplete).
    /// </summary>
    public static readonly (string Goal, float Amount)[] Stages =
    [
        ("Infection_Progress1", 0.25f),
        ("Infection_Progress2", 0.5f),
        ("Infection_Progress3", 0.75f),
        ("Infection_Progress4", 1f)
    ];

    /// <summary>
    ///     The infection a player has at this point of the story.
    /// </summary>
    /// <param name="isGoalComplete">Whether a story goal of the world is complete.</param>
    /// <param name="startingAmount">The infection a new player starts with.</param>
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

    /// <summary>
    ///     Whether the infection has been revealed on the player's hand (Player.infectionRevealed). Stays true after the
    ///     cure, as in the game; the hand is then clean because the amount is 0.
    /// </summary>
    public static bool IsRevealed(Func<string, bool> isGoalComplete)
    {
        return isGoalComplete(REVEAL_GOAL);
    }
}

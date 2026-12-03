using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Unlockables;

internal sealed class StoryGoalData
{
    /// <summary>
    ///     Story goal keys compare as in the game, whose StoryGoalManager.completedGoals ignores case: the console's
    ///     <c>goal</c> command, for one, completes a goal under its lower-case key.
    /// </summary>
    public static readonly StringComparer GoalKeyComparer = StringComparer.OrdinalIgnoreCase;

    private ThreadSafeSet<string> completedGoals = new([], GoalKeyComparer);

    /// <remarks>
    ///     Set by a loaded save too, whose set may compare as the deserializer made it: the keys are taken into a set that
    ///     ignores case, so a key saved in lower case still counts.
    /// </remarks>
    public ThreadSafeSet<string> CompletedGoals
    {
        get => completedGoals;
        set => completedGoals = new ThreadSafeSet<string>(value, GoalKeyComparer);
    }

    public ThreadSafeQueue<string> RadioQueue { get; } = [];

    public ThreadSafeList<NitroxScheduledGoal> ScheduledGoals { get; set; } = [];

    public static StoryGoalData From(StoryGoalData storyGoals, StoryScheduler storyScheduler)
    {
        storyGoals.ScheduledGoals = new ThreadSafeList<NitroxScheduledGoal>(storyScheduler.GetScheduledStories());
        return storyGoals;
    }
}

using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Unlockables;

internal sealed class StoryGoalData
{
    // As the game's StoryGoalManager.completedGoals, which ignores case
    public static readonly StringComparer GoalKeyComparer = StringComparer.OrdinalIgnoreCase;

    private ThreadSafeSet<string> completedGoals = new([], GoalKeyComparer);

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

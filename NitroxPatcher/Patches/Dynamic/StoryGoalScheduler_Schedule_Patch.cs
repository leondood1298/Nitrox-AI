using System;
using System.Linq;
using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.Subnautica.Packets;
using Story;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class StoryGoalScheduler_Schedule_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((StoryGoalScheduler t) => t.Schedule(default));

    // __state is true if the entry was already scheduled for this time or earlier, in which case we cancel the scheduling
    public static bool Prefix(StoryGoal goal, out bool __state)
    {
        float timeExecute = (DayNightCycle.main ? DayNightCycle.main.timePassedAsFloat : 0f) + goal.delay;
        bool isSameGoal(ScheduledGoal scheduledGoal) => string.Equals(scheduledGoal.goalKey, goal.key, StringComparison.OrdinalIgnoreCase);

        __state = StoryGoalScheduler.main.schedule.Any(scheduledGoal => isSameGoal(scheduledGoal) && scheduledGoal.timeExecute <= timeExecute) ||
                  (goal.goalType == Story.GoalType.Radio && StoryGoalManager.main.pendingRadioMessages.Contains(goal.key, StringComparer.OrdinalIgnoreCase)) ||
                  StoryGoalManager.main.completedGoals.Contains(goal.key);

        if (__state)
        {
            Log.Debug($"Prevented a goal from being scheduled: {goal}");
        }
        else
        {
            StoryGoalScheduler.main.schedule.RemoveAll(isSameGoal);
            Log.Debug($"A goal was scheduled: {goal}");
        }

        return !__state;
    }

    public static void Postfix(StoryGoal goal, bool __state)
    {
        // The ending schedules the launch goal and pauses the scheduler; the server must not run and save that goal
        if (__state || goal.delay == 0f || !Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || LaunchRocket.launchStarted)
        {
            return;
        }

        float timeExecute = StoryGoalScheduler.main.schedule.GetLast().timeExecute;
        Resolve<IPacketSender>().Send(new Schedule(timeExecute, goal.key, (int)goal.goalType));
    }
}

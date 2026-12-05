using System;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace NitroxClient.GameLogic;

/// <summary>
///     Rebuilds the Sunbeam's countdown and shoot-down line of a joining player from the server's schedule; the game keeps
///     both in its own save (StoryGoalCustomEventHandler).
/// </summary>
public static class SunbeamTimeline
{
    public const string RANGE_CHECK_GOAL = "SunbeamCheckPlayerRange";

    // The range check comes when the countdown display reaches zero (StoryGoalCustomEventHandler.endTime)
    private static readonly Dictionary<string, float> offsetsFromCountdownStart = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PrecursorGunAimCheck"] = 2370f,
        [RANGE_CHECK_GOAL] = 2400f
    };

    internal static bool TryGetCountdownStart(IEnumerable<NitroxScheduledGoal> scheduled, out float countdownStart)
    {
        foreach (NitroxScheduledGoal goal in scheduled)
        {
            if (offsetsFromCountdownStart.TryGetValue(goal.GoalKey, out float offset))
            {
                countdownStart = goal.TimeExecute - offset;
                return true;
            }
        }
        countdownStart = 0;
        return false;
    }

    // The range check ran before we joined; its moment is known from any pick still scheduled
    internal static bool TryGetOwnDestroyLineTime(string ownKey, float ownDelay, string otherKey, float otherDelay, IEnumerable<NitroxScheduledGoal> scheduled, double now, out float timeExecute)
    {
        List<NitroxScheduledGoal> picks = scheduled.ToList();
        NitroxScheduledGoal ownPick = picks.Find(goal => string.Equals(goal.GoalKey, ownKey, StringComparison.OrdinalIgnoreCase));
        NitroxScheduledGoal otherPick = picks.Find(goal => string.Equals(goal.GoalKey, otherKey, StringComparison.OrdinalIgnoreCase));
        if (ownPick != null)
        {
            timeExecute = ownPick.TimeExecute;
        }
        else if (otherPick != null)
        {
            timeExecute = otherPick.TimeExecute - otherDelay + ownDelay;
        }
        else
        {
            timeExecute = 0;
            return false;
        }
        return timeExecute > now;
    }
}

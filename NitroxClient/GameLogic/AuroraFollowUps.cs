using System;
using System.Collections.Generic;
using System.Linq;

namespace NitroxClient.GameLogic;

/// <summary>
///     The story goals that follow from the Aurora's warnings and explosion through compound goals (CompoundGoalTracker).
///     Restoring the Aurora takes them back too, so they happen again after the next explosion.
/// </summary>
public static class AuroraFollowUps
{
    public static List<string> Find(IEnumerable<string> auroraGoals, IEnumerable<(string Key, string[] Preconditions)> compoundGoals)
    {
        List<(string Key, string[] Preconditions)> goals = compoundGoals.ToList();
        HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);
        foreach (string goal in auroraGoals)
        {
            taken.Add(goal);
            taken.Add(PendingRadioMessages.GetPlayedGoal(goal));
        }

        List<string> followers = [];
        bool found = true;
        while (found)
        {
            found = false;
            foreach ((string key, string[] preconditions) in goals)
            {
                if (!taken.Contains(key) && preconditions != null && preconditions.Any(taken.Contains))
                {
                    taken.Add(key);
                    taken.Add(PendingRadioMessages.GetPlayedGoal(key));
                    followers.Add(key);
                    followers.Add(PendingRadioMessages.GetPlayedGoal(key));
                    found = true;
                }
            }
        }
        return followers;
    }

    // The tracker drops a compound goal once it triggered and would never trigger it again
    public static bool MustTrackAgain(string key, string[] preconditions, ICollection<string> takenBack)
    {
        return takenBack.Contains(key) && preconditions != null && preconditions.Any(takenBack.Contains);
    }
}

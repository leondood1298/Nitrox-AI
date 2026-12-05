using System;
using System.Collections.Generic;
using System.Linq;

namespace NitroxClient.GameLogic;

/// <summary>
///     Keeps StoryGoalManager.pendingRadioMessages in step with the server's radio queue.
/// </summary>
public static class PendingRadioMessages
{
    // StoryGoalManager.ExecutePendingRadioMessage plays the head of the queue.
    public static bool TryMoveToFront(List<string> pendingMessages, string messageKey)
    {
        int index = pendingMessages.FindIndex(key => string.Equals(key, messageKey, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return false;
        }
        if (index > 0)
        {
            string key = pendingMessages[index];
            pendingMessages.RemoveAt(index);
            pendingMessages.Insert(0, key);
        }
        return true;
    }

    // Radio.PlayRadioMessage plays 1.25 s after the click; if a remote click played the message meanwhile, nothing plays.
    public static bool TryReadyClickedMessage(List<string> pendingMessages, string clickedMessage)
    {
        if (clickedMessage == null)
        {
            return pendingMessages.Count > 0;
        }
        return TryMoveToFront(pendingMessages, clickedMessage);
    }

    public static string GetPlayedGoal(string messageKey) => $"OnPlay{messageKey}";

    // Messages that arrived by packet while loading are already queued: each is kept once, the server's order first.
    public static void Merge(List<string> pendingMessages, IEnumerable<string> serverQueue, Func<string, bool> isGoalComplete)
    {
        List<string> merged = [];
        HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
        foreach (string key in serverQueue.Concat(pendingMessages))
        {
            if (!isGoalComplete(GetPlayedGoal(key)) && added.Add(key))
            {
                merged.Add(key);
            }
        }
        pendingMessages.Clear();
        pendingMessages.AddRange(merged);
    }
}

using System.Collections.Generic;

namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     Keeps an animator switch on for a minimum time. A knife swing turns "using_tool" on for a single frame, so on and off
///     can arrive in the same frame here, and an animator that never sees the switch on never plays the swing.
/// </summary>
public sealed class AnimatorPulseHold(float minimumOnSeconds)
{
    private readonly Dictionary<string, float> switchedOnAt = [];
    private readonly Dictionary<string, float> switchOffAt = [];

    /// <returns>False if switching off has to wait; <see cref="TakeDue" /> then returns the parameter.</returns>
    public bool Request(string parameter, bool value, float now)
    {
        if (value)
        {
            switchOffAt.Remove(parameter);
            switchedOnAt[parameter] = now;
            return true;
        }

        if (switchedOnAt.TryGetValue(parameter, out float onAt) && now - onAt < minimumOnSeconds)
        {
            switchOffAt[parameter] = onAt + minimumOnSeconds;
            return false;
        }

        switchedOnAt.Remove(parameter);
        return true;
    }

    public List<string> TakeDue(float now)
    {
        List<string> due = [];
        if (switchOffAt.Count == 0)
        {
            return due;
        }

        foreach (KeyValuePair<string, float> pending in switchOffAt)
        {
            if (now >= pending.Value)
            {
                due.Add(pending.Key);
            }
        }
        foreach (string parameter in due)
        {
            switchOffAt.Remove(parameter);
            switchedOnAt.Remove(parameter);
        }
        return due;
    }

    public void Clear()
    {
        switchedOnAt.Clear();
        switchOffAt.Clear();
    }
}

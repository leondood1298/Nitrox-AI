using System;
using System.Collections.Generic;
using System.Linq;

namespace NitroxClient.GameLogic;

/// <summary>
///     The times of the Aurora's warnings (AuroraWarnings.Update) and explosion steps (CrashedShipExploder.Update). The game
///     acts on only one of them per frame, so a time skip has to step the clock through each.
/// </summary>
public static class AuroraTimeline
{
    internal static List<double> GetStepsPassed(double from, double to, float timeToStartWarning, float timeToStartCountdown)
    {
        return GetTimes(timeToStartWarning, timeToStartCountdown).Where(time => time >= from && time < to)
                                                                 .OrderBy(time => time)
                                                                 .Select(time => (double)JustAbove(time))
                                                                 .ToList();
    }

    // Single precision with Mathf.Lerp's arithmetic, like the game
    private static IEnumerable<float> GetTimes(float timeToStartWarning, float timeToStartCountdown)
    {
        float span = timeToStartCountdown - timeToStartWarning;
        yield return timeToStartWarning + span * 0.2f;
        yield return timeToStartWarning + span * 0.5f;
        yield return timeToStartWarning + span * 0.8f;
        // The last warning, then the steps of CrashedShipExploder.Update
        yield return timeToStartCountdown;
        yield return timeToStartCountdown + 24f;
        yield return timeToStartCountdown + 25f;
        yield return timeToStartCountdown + 27f;
    }

    internal static float JustAbove(float time)
    {
        int bits = BitConverter.ToInt32(BitConverter.GetBytes(time), 0);
        return BitConverter.ToSingle(BitConverter.GetBytes(bits + 1), 0);
    }
}

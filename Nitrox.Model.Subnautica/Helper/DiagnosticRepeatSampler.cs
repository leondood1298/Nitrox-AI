using System;
using System.Collections.Generic;

namespace Nitrox.Model.Subnautica.Helper;

/// <summary>
///     Writes the first two repeats of a diagnostic line, then only every power of two. Not thread safe: callers hold their own lock.
/// </summary>
public sealed class DiagnosticRepeatSampler
{
    private readonly int keyCapacity;
    private readonly Dictionary<string, long> occurrencesByKey;
    private readonly Queue<string> keysInArrivalOrder;

    // Keys come from client-chosen ids and reasons, so the oldest is forgotten beyond this many
    public DiagnosticRepeatSampler(int keyCapacity)
    {
        this.keyCapacity = Math.Max(1, keyCapacity);
        occurrencesByKey = new Dictionary<string, long>(this.keyCapacity);
        keysInArrivalOrder = new Queue<string>(this.keyCapacity);
    }

    /// <returns>True when this occurrence should be written.</returns>
    public bool Observe(string key, out long occurrences)
    {
        if (!occurrencesByKey.TryGetValue(key, out occurrences))
        {
            if (occurrencesByKey.Count >= keyCapacity)
            {
                occurrencesByKey.Remove(keysInArrivalOrder.Dequeue());
            }
            keysInArrivalOrder.Enqueue(key);
        }
        occurrences++;
        occurrencesByKey[key] = occurrences;
        return IsSampledOccurrence(occurrences);
    }

    public static bool IsSampledOccurrence(long occurrences) => occurrences <= 2 || (occurrences & (occurrences - 1)) == 0;
}

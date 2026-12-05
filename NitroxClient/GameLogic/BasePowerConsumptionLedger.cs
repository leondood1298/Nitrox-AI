using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     Adds up the energy we took from remote power sources, to report it a few times a second instead of every frame.
/// </summary>
internal sealed class BasePowerConsumptionLedger
{
    internal const float REPORT_INTERVAL_SECONDS = 0.25f;

    // Smaller amounts wait for a later report
    internal const float MIN_REPORT_AMOUNT = 0.001f;

    private readonly Dictionary<NitroxId, float> pendingBySource = [];
    private readonly List<NitroxId> dueSources = [];
    private float lastReportTime = float.NegativeInfinity;

    public void Record(NitroxId sourceId, float consumed)
    {
        if (consumed <= 0f || float.IsNaN(consumed) || float.IsInfinity(consumed))
        {
            return;
        }
        pendingBySource.TryGetValue(sourceId, out float pending);
        pendingBySource[sourceId] = pending + consumed;
    }

    public IReadOnlyList<KeyValuePair<NitroxId, float>> TakeDue(float now)
    {
        if (pendingBySource.Count == 0 || now - lastReportTime < REPORT_INTERVAL_SECONDS)
        {
            return [];
        }

        List<KeyValuePair<NitroxId, float>> due = [];
        dueSources.Clear();
        foreach (KeyValuePair<NitroxId, float> pending in pendingBySource)
        {
            if (pending.Value >= MIN_REPORT_AMOUNT)
            {
                due.Add(pending);
                dueSources.Add(pending.Key);
            }
        }
        foreach (NitroxId sourceId in dueSources)
        {
            pendingBySource.Remove(sourceId);
        }
        if (due.Count > 0)
        {
            lastReportTime = now;
        }
        return due;
    }
}

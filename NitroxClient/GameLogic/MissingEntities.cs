using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     Tells the server about entities we have whose objects do not exist here: a held lock without its object, or a
///     remote entity whose movement keeps arriving. The server then passes the lock on and sends the entity again.
/// </summary>
public class MissingEntities(SimulationOwnership simulationOwnership)
{
    // Long enough for a spawn on its way: the answer to a cell just loaded, or the spawn queue.
    public const float WAIT_BEFORE_ASKING = 1f;

    public const float ASK_INTERVAL = 5f;

    public const float CHECK_INTERVAL = 2f;

    private const float SUMMARY_INTERVAL = 60f;

    private const int MAX_TRACKED = 256;

    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly Dictionary<NitroxId, float> nextAskTimeById = [];
    private float nextCheckTime;
    private float nextSummaryTime = SUMMARY_INTERVAL;

    public void MovedWithoutObject(NitroxId id, float now, bool mayAsk)
    {
        if (!nextAskTimeById.TryGetValue(id, out float nextAskTime))
        {
            if (nextAskTimeById.Count >= MAX_TRACKED)
            {
                nextAskTimeById.Clear();
            }
            nextAskTimeById[id] = now + WAIT_BEFORE_ASKING;
            return;
        }
        if (!mayAsk || now < nextAskTime)
        {
            return;
        }
        nextAskTimeById[id] = now + ASK_INTERVAL;
        simulationOwnership.ReportMissing(id, "moved");
    }

    public void Found(NitroxId id)
    {
        nextAskTimeById.Remove(id);
        simulationOwnership.ForgetLoggedMissing(id);
    }

    /// <param name="needsNoReport">True for an entity whose object exists here, or one that has none in any client.</param>
    public void CheckHeldLocks(float now, bool mayAsk, Func<NitroxId, bool> needsNoReport)
    {
        if (now < nextCheckTime || !mayAsk)
        {
            return;
        }
        nextCheckTime = now + CHECK_INTERVAL;
        foreach (NitroxId id in simulationOwnership.GetHeldWithoutObject(needsNoReport))
        {
            simulationOwnership.ReportMissing(id, "held");
        }
        if (now >= nextSummaryTime)
        {
            nextSummaryTime = now + SUMMARY_INTERVAL;
            int reports = simulationOwnership.TakeMissingReportCount();
            if (reports > 0)
            {
                Log.Info($"[MOB1] ev=summary reports={reports} seconds={SUMMARY_INTERVAL}");
            }
        }
    }
}

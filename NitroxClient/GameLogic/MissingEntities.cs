using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     Tells the server about entities it counts the local player as having whose objects do not exist here, whatever lost
///     them (a skipped spawn, a copy removed while it swam into a cell that was not awake yet, a destroy):
///     <list type="bullet">
///         <item>a lock held here is checked against the objects every <see cref="CHECK_INTERVAL" />;</item>
///         <item>a copy shows up missing when the server keeps sending its movement.</item>
///     </list>
///     The server then passes the lock on and sends the entity again (SimulationOwnershipRelease).
/// </summary>
public class MissingEntities(SimulationOwnership simulationOwnership)
{
    /// <summary>Long enough for a spawn that is on its way: the answer to a cell just loaded, or the spawn queue.</summary>
    public const float WAIT_BEFORE_ASKING = 1f;

    /// <summary>A spawn that fails here again is not asked for at every movement.</summary>
    public const float ASK_INTERVAL = 5f;

    /// <summary>The locks held here are few: looking at all of them this often costs nothing.</summary>
    public const float CHECK_INTERVAL = 2f;

    private const float SUMMARY_INTERVAL = 60f;

    /// <summary>Entities that stopped moving without being found again are forgotten past this many.</summary>
    private const int MAX_TRACKED = 256;

    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly Dictionary<NitroxId, float> nextAskTimeById = [];
    private float nextCheckTime;
    private float nextSummaryTime = SUMMARY_INTERVAL;

    /// <param name="mayAsk">False while joining or spawning, when the object may still be on its way.</param>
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

    /// <summary>Gives back the locks held here whose objects do not exist.</summary>
    /// <param name="mayAsk">False while spawning or rebuilding bases, when objects may still be on their way.</param>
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

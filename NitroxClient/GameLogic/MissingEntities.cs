using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     Asks the server again for an entity whose movement it keeps sending while its object does not exist here: the server
///     counts the local player as seeing it, so the spawn was lost on the way (skipped, or the copy removed while it swam into a
///     cell that was not awake yet), and only loading its cell again would bring it back.
/// </summary>
public class MissingEntities(SimulationOwnership simulationOwnership)
{
    /// <summary>Long enough for a spawn that is on its way: the answer to a cell just loaded, or the spawn queue.</summary>
    public const float WAIT_BEFORE_ASKING = 1f;

    /// <summary>A spawn that fails here again is not asked for at every movement.</summary>
    public const float ASK_INTERVAL = 5f;

    /// <summary>Entities that stopped moving without being found again are forgotten past this many.</summary>
    private const int MAX_TRACKED = 256;

    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly Dictionary<NitroxId, float> nextAskTimeById = [];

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
        simulationOwnership.ReportMissing(id);
    }

    public void Found(NitroxId id) => nextAskTimeById.Remove(id);
}

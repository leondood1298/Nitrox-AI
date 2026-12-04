using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

/// <summary>
///     Leaks of base cells that were welded shut. A cell damaged again opens a leak with a new id, so a
///     <see cref="BaseLeakEntity" /> naming a repaired leak was sent before its sender heard of the repair. Applied after
///     the repair, it would open the leak again where nothing closes it any more.
/// </summary>
public sealed class RepairedBaseLeaks
{
    private readonly HashSet<NitroxId> leakIds = [];

    /// <returns>False if the leak was repaired before (two welders closed it at the same moment).</returns>
    public bool Add(NitroxId leakId)
    {
        lock (leakIds)
        {
            return leakIds.Add(leakId);
        }
    }

    public bool Contains(NitroxId leakId)
    {
        lock (leakIds)
        {
            return leakIds.Contains(leakId);
        }
    }
}

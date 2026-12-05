using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

/// <summary>
///     Welded leaks. A new leak gets a new id, so a <see cref="BaseLeakEntity" /> naming a repaired one is stale and must not reopen it.
/// </summary>
public sealed class RepairedBaseLeaks
{
    private readonly HashSet<NitroxId> leakIds = [];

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

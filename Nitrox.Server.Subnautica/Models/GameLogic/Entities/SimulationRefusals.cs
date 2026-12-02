using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     The vehicles one player's game said it cannot simulate now: the game holds an unpiloted vehicle still while the
///     world around it is not built, and no distance the server could compute says exactly when that is. A refusal
///     holds while neither the player nor the vehicle has moved <see cref="EntitySimulation.MOVED_THRESHOLD" /> along
///     any axis since it was made; after that the world around them is another one, and the game says again if it
///     still cannot.
/// </summary>
internal sealed class SimulationRefusals
{
    private readonly Dictionary<NitroxId, (NitroxVector3 PlayerPosition, NitroxVector3 EntityPosition)> refusalsById = [];

    /// <summary>
    ///     Read without the lock as a shortcut: nearly every player has refused nothing.
    /// </summary>
    private volatile int count;

    public void Refuse(NitroxId entityId, NitroxVector3 playerPosition, NitroxVector3 entityPosition)
    {
        lock (refusalsById)
        {
            refusalsById[entityId] = (playerPosition, entityPosition);
            count = refusalsById.Count;
        }
    }

    /// <summary>
    ///     Whether the refusal of <paramref name="entityId" /> still holds for the player at
    ///     <paramref name="playerPosition" /> and the entity at <paramref name="entityPosition" />. One that no longer
    ///     holds is forgotten.
    /// </summary>
    public bool HasRefused(NitroxId entityId, NitroxVector3 playerPosition, NitroxVector3 entityPosition)
    {
        if (count == 0)
        {
            return false;
        }
        lock (refusalsById)
        {
            if (!refusalsById.TryGetValue(entityId, out (NitroxVector3 PlayerPosition, NitroxVector3 EntityPosition) refusal))
            {
                return false;
            }
            if (!EntitySimulation.HasMovedSinceCheck(refusal.PlayerPosition, playerPosition) && !EntitySimulation.HasMovedSinceCheck(refusal.EntityPosition, entityPosition))
            {
                return true;
            }
            refusalsById.Remove(entityId);
            count = refusalsById.Count;
            return false;
        }
    }

    /// <summary>
    ///     Whether a refusal of <paramref name="entityId" /> is remembered, whether or not it still holds. For the
    ///     diagnostics.
    /// </summary>
    public bool Contains(NitroxId entityId)
    {
        if (count == 0)
        {
            return false;
        }
        lock (refusalsById)
        {
            return refusalsById.ContainsKey(entityId);
        }
    }

    public void Clear()
    {
        lock (refusalsById)
        {
            refusalsById.Clear();
            count = 0;
        }
    }
}

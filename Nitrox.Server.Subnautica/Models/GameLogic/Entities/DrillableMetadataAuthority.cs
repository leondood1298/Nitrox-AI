using System;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Each client drills its own copy of a deposit and reports all chunks, so each chunk keeps the lowest health reported.
///     The one way back up is the game restoring a fully drilled deposit (the ion cube deposit in the Primary Containment Facility).
/// </summary>
internal static class DrillableMetadataAuthority
{
    public static DrillableMetadata? Merge(DrillableMetadata? stored, DrillableMetadata requested, bool mayBeRestored)
    {
        if (stored?.ChunkHealth == null || requested.ChunkHealth == null)
        {
            return requested;
        }
        if (stored.ChunkHealth.Length != requested.ChunkHealth.Length)
        {
            return null;
        }
        if (mayBeRestored && stored.ChunkHealth.All(health => health <= 0f) && requested.ChunkHealth.All(health => health > 0f))
        {
            return requested;
        }

        float[] merged = new float[stored.ChunkHealth.Length];
        for (int i = 0; i < merged.Length; i++)
        {
            merged[i] = Math.Min(stored.ChunkHealth[i], requested.ChunkHealth[i]);
        }
        return new DrillableMetadata(merged, Math.Max(stored.TimeLastDrilled, requested.TimeLastDrilled));
    }

    public static bool SenderIsBehind(DrillableMetadata requested, DrillableMetadata accepted)
    {
        if (requested.ChunkHealth == null || accepted.ChunkHealth == null)
        {
            return false;
        }
        for (int i = 0; i < requested.ChunkHealth.Length; i++)
        {
            if (requested.ChunkHealth[i] > accepted.ChunkHealth[i])
            {
                return true;
            }
        }
        return false;
    }
}

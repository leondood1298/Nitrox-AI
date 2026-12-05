using System;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Helpers;

namespace NitroxClient.GameLogic;

/// <summary>
///     Merges throttled <see cref="CreatureInfectionMetadata" /> updates field by field so a pending one replaced by the next
///     does not lose its change: what the newer one decided wins.
/// </summary>
public static class CreatureMetadataUpdates
{
    public static EntityMetadataUpdate Merge(EntityMetadataUpdate pending, EntityMetadataUpdate next)
    {
        if (pending.Id != next.Id || pending.NewValue is not CreatureInfectionMetadata older || next.NewValue is not CreatureInfectionMetadata newer)
        {
            return next;
        }
        return new EntityMetadataUpdate(next.Id, Merge(older, newer));
    }

    public static CreatureInfectionMetadata Merge(CreatureInfectionMetadata older, CreatureInfectionMetadata newer)
    {
        float infectedAmount = CreatureMetadata.IsDecided(newer.InfectedAmount) ? newer.InfectedAmount : older.InfectedAmount;
        CreatureInfectionMetadata merged = new(infectedAmount, Math.Max(older.EnzymeEndTime, newer.EnzymeEndTime));
        if (newer.HasLeash || older.HasLeash)
        {
            merged.WithLeash(newer.HasLeash ? newer.LeashPosition : older.LeashPosition);
        }
        if (newer.HasSize || older.HasSize)
        {
            merged.WithSize(newer.HasSize ? newer.Size : older.Size);
        }
        return merged;
    }
}

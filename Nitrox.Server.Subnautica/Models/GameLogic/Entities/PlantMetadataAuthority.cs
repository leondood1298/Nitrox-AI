using System;
using System.Collections.Generic;
using System.Globalization;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Every client reports the whole plant, which may be stale. A fruit picked in any report stays picked; only the player
///     simulating the planter grows fruit back, and not one picked moments ago. Health only goes down, except from that player.
/// </summary>
internal static class PlantMetadataAuthority
{
    /// <returns>Null when the report cannot be merged (another number of fruit).</returns>
    public static FruitPlantMetadata? MergeFruit(FruitPlantMetadata? stored, FruitPlantMetadata? requested, bool senderDecides, Func<int, bool> pickedLately)
    {
        if (requested == null)
        {
            return stored;
        }
        if (stored?.PickedStates == null || requested.PickedStates == null)
        {
            return requested;
        }
        if (stored.PickedStates.Length != requested.PickedStates.Length)
        {
            return null;
        }

        bool[] merged = new bool[stored.PickedStates.Length];
        for (int i = 0; i < merged.Length; i++)
        {
            bool grownBack = stored.PickedStates[i] && !requested.PickedStates[i];
            merged[i] = grownBack ? !(senderDecides && !pickedLately(i)) : stored.PickedStates[i] || requested.PickedStates[i];
        }
        // Another player's pick can only start the timer later
        float timeNextFruit = senderDecides ? requested.TimeNextFruit : Math.Max(stored.TimeNextFruit, requested.TimeNextFruit);
        return new FruitPlantMetadata(merged, timeNextFruit);
    }

    /// <inheritdoc cref="MergeFruit" />
    public static PlantableMetadata? MergePlantable(PlantableMetadata? stored, PlantableMetadata requested, bool senderDecides, Func<int, bool> pickedLately)
    {
        if (stored == null)
        {
            return requested;
        }
        FruitPlantMetadata? fruit = MergeFruit(stored.FruitPlantMetadata, requested.FruitPlantMetadata, senderDecides, pickedLately);
        if (fruit == null && (stored.FruitPlantMetadata != null || requested.FruitPlantMetadata != null))
        {
            return null;
        }
        float timeStartGrowth = stored.TimeStartGrowth != -1f ? stored.TimeStartGrowth : requested.TimeStartGrowth;
        return new PlantableMetadata(timeStartGrowth, stored.SlotID, fruit, MergeHealth(stored.Health, requested.Health, senderDecides));
    }

    // A health of zero or less is no report: a plant's death is its removal
    public static float MergeHealth(float stored, float requested, bool senderDecides)
    {
        if (requested <= 0f)
        {
            return stored;
        }
        if (senderDecides || stored <= 0f)
        {
            return requested;
        }
        return Math.Min(stored, requested);
    }

    public static IEnumerable<int> NewlyPicked(FruitPlantMetadata? stored, FruitPlantMetadata? accepted)
    {
        if (accepted?.PickedStates == null)
        {
            yield break;
        }
        for (int i = 0; i < accepted.PickedStates.Length; i++)
        {
            bool wasPicked = stored?.PickedStates != null && i < stored.PickedStates.Length && stored.PickedStates[i];
            if (accepted.PickedStates[i] && !wasPicked)
            {
                yield return i;
            }
        }
    }

    /// <returns>Fruit the sender's client grew (or still showed) that the merge keeps picked.</returns>
    public static IEnumerable<int> RefusedGrowths(FruitPlantMetadata? requested, FruitPlantMetadata? accepted)
    {
        if (requested?.PickedStates == null || accepted?.PickedStates == null)
        {
            yield break;
        }
        for (int i = 0; i < requested.PickedStates.Length && i < accepted.PickedStates.Length; i++)
        {
            if (!requested.PickedStates[i] && accepted.PickedStates[i])
            {
                yield return i;
            }
        }
    }

    public static string Describe(FruitPlantMetadata? fruit)
    {
        if (fruit?.PickedStates == null)
        {
            return "-";
        }
        return $"[{string.Join(",", FruitPlantMetadata.PresentIndices(fruit.PickedStates))}]/{fruit.PickedStates.Length}@{fruit.TimeNextFruit.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <returns>True when the sender's copy differs from the merged state, so it must be given the merged one.</returns>
    public static bool SenderIsBehind(FruitPlantMetadata? requested, FruitPlantMetadata? accepted)
    {
        if (requested?.PickedStates == null || accepted?.PickedStates == null)
        {
            return false;
        }
        for (int i = 0; i < requested.PickedStates.Length && i < accepted.PickedStates.Length; i++)
        {
            if (requested.PickedStates[i] != accepted.PickedStates[i])
            {
                return true;
            }
        }
        return requested.TimeNextFruit != accepted.TimeNextFruit;
    }

    /// <inheritdoc cref="SenderIsBehind(FruitPlantMetadata, FruitPlantMetadata)" />
    public static bool SenderIsBehind(PlantableMetadata requested, PlantableMetadata accepted)
    {
        return SenderIsBehind(requested.FruitPlantMetadata, accepted.FruitPlantMetadata) ||
               (requested.Health > 0f && accepted.Health > 0f && requested.Health != accepted.Health) ||
               requested.SlotID != accepted.SlotID;
    }
}

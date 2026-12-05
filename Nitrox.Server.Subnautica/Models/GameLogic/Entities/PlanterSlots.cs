using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Two players planting at once may choose the same slot. The first seed to reach the server keeps it; the later one takes
///     the first free slot of its size, as the game would have given it.
/// </summary>
internal static class PlanterSlots
{
    // The growth start of a plant that grew at once (planted grown, or a copy of a grown plant)
    private const float NO_GROWTH = -1f;

    /// <param name="slotToTake">When taken: the free slot, <see cref="PlanterSlotTaken.PLANTER_FULL" />, or <see cref="PlanterSlotTaken.ANY_FREE_SLOT" /> for an unknown layout.</param>
    public static bool IsTaken(Entity planter, Entity planted, out int slotToTake)
    {
        slotToTake = PlanterSlotTaken.ANY_FREE_SLOT;
        if (planted is not InventoryItemEntity || planted.Metadata is not PlantableMetadata { SlotID: >= 0 } plantedMetadata)
        {
            return false;
        }
        List<int> heldSlots = HeldSlots(planter.ChildEntities.Where(child => child.Id != planted.Id));
        if (!PlanterLayout.TryGet(planter, out PlanterLayout? layout))
        {
            return heldSlots.Contains(plantedMetadata.SlotID);
        }
        if (!heldSlots.Any(heldSlot => layout.Overlap(heldSlot, plantedMetadata.SlotID)))
        {
            return false;
        }
        int freeSlot = layout.FreeSlot(heldSlots, layout.IsBig(plantedMetadata.SlotID));
        slotToTake = freeSlot == PlanterLayout.NO_SLOT ? PlanterSlotTaken.PLANTER_FULL : freeSlot;
        return true;
    }

    /// <summary>
    ///     Of saved plants that stand on each other, the first keeps its slot and the others move to a free slot or are removed.
    ///     Copies of a grown plant (no slot, or in its seed's slot without a growth start) are removed.
    /// </summary>
    public static PlanterRepair RepairAfterLoad(IEnumerable<Entity> entities)
    {
        PlanterRepair repair = new([], []);
        foreach (Entity planter in entities)
        {
            if (!PlanterLayout.TryGet(planter, out PlanterLayout? layout))
            {
                continue;
            }
            List<Entity> kept = [];
            // A seed before the copies of its grown plant, which have no growth start
            foreach (Entity child in planter.ChildEntities.OrderBy(child => child.Metadata is PlantableMetadata { TimeStartGrowth: NO_GROWTH }))
            {
                if (child is not InventoryItemEntity)
                {
                    continue;
                }
                if (child.Metadata is not PlantableMetadata { SlotID: >= 0 } metadata)
                {
                    repair.Removed.Add(new PlanterRepair.Removal(child, "was in no slot (a copy of a grown plant)"));
                    continue;
                }
                if (metadata.TimeStartGrowth == NO_GROWTH && kept.Any(other => IsSeedOf(other, child)))
                {
                    repair.Removed.Add(new PlanterRepair.Removal(child, "was a copy of the grown plant of the seed in its slot"));
                    continue;
                }
                List<int> heldSlots = HeldSlots(kept);
                if (heldSlots.Any(heldSlot => layout.Overlap(heldSlot, metadata.SlotID)))
                {
                    int freeSlot = layout.FreeSlot(heldSlots, layout.IsBig(metadata.SlotID));
                    if (freeSlot == PlanterLayout.NO_SLOT)
                    {
                        repair.Removed.Add(new PlanterRepair.Removal(child, "stood on another plant in a full planter"));
                        continue;
                    }
                    repair.Moved.Add(new PlanterRepair.Move(child, metadata.SlotID, freeSlot));
                    metadata.SlotID = freeSlot;
                }
                kept.Add(child);
            }
        }
        return repair;
    }

    // A planted seed takes its plant's TechType
    private static bool IsSeedOf(Entity seed, Entity copy) =>
        seed.Metadata is PlantableMetadata seedMetadata && copy.Metadata is PlantableMetadata copyMetadata && seedMetadata.SlotID == copyMetadata.SlotID && Equals(seed.TechType, copy.TechType);

    private static List<int> HeldSlots(IEnumerable<Entity> planterChildren) =>
        [.. planterChildren.Select(child => child.Metadata).OfType<PlantableMetadata>().Where(metadata => metadata.SlotID >= 0).Select(metadata => metadata.SlotID)];
}

/// <param name="Removed">Plants to take out of the world: they are still in the registry.</param>
internal sealed record PlanterRepair(List<PlanterRepair.Removal> Removed, List<PlanterRepair.Move> Moved)
{
    public sealed record Move(Entity Plant, int FromSlot, int ToSlot);

    public sealed record Removal(Entity Plant, string Reason);
}

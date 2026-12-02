using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     A plant stands on its slot alone: no other plant in that slot, nor a large plant over a small one or the other way
///     round (see <see cref="PlanterLayout" />). Two players who plant at the same moment both choose a slot their own game
///     shows free. The server decides: the first seed to reach it keeps its slot, and the later one takes the first free
///     slot of its size, the one the game would have given it. Every game is told that slot (the later player's game with
///     <see cref="PlanterSlotTaken" />, the others with the seed itself), so the plants stand alike everywhere and the saved
///     world never holds two plants on one ground.
/// </summary>
internal static class PlanterSlots
{
    /// <param name="planter">The planter on the server, with what it holds.</param>
    /// <param name="planted">A seed that a game reports planted in the planter.</param>
    /// <param name="slotToTake">
    ///     When taken: the free slot the seed goes to, or <see cref="PlanterSlotTaken.PLANTER_FULL" />, or
    ///     <see cref="PlanterSlotTaken.ANY_FREE_SLOT" /> for a planter whose layout the server does not know.
    /// </param>
    /// <returns>True when another plant stands where <paramref name="planted" /> was planted.</returns>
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
    ///     Gives every plant of a saved world its own ground: of plants that stand on each other (planted at the same
    ///     moment by builds that compared slot numbers only), the first keeps its slot and the others move to a free slot
    ///     of their size, or are removed when the planter has none left. Without this every game would place them its own
    ///     way and each join could move them again.
    /// </summary>
    /// <param name="entities">Every entity of the world; the planters among them are repaired in place.</param>
    public static PlanterRepair RepairAfterLoad(IEnumerable<Entity> entities)
    {
        PlanterRepair repair = new([], []);
        foreach (Entity planter in entities)
        {
            if (!PlanterLayout.TryGet(planter, out PlanterLayout? layout))
            {
                continue;
            }
            List<int> heldSlots = [];
            foreach (Entity child in planter.ChildEntities)
            {
                if (child is not InventoryItemEntity || child.Metadata is not PlantableMetadata { SlotID: >= 0 } metadata)
                {
                    continue;
                }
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
                heldSlots.Add(metadata.SlotID);
            }
        }
        return repair;
    }

    private static List<int> HeldSlots(IEnumerable<Entity> planterChildren) =>
        [.. planterChildren.Select(child => child.Metadata).OfType<PlantableMetadata>().Where(metadata => metadata.SlotID >= 0).Select(metadata => metadata.SlotID)];
}

/// <param name="Removed">Plants to take out of the world: they are still in the registry.</param>
/// <param name="Moved">Plants that now stand in another slot.</param>
internal sealed record PlanterRepair(List<PlanterRepair.Removal> Removed, List<PlanterRepair.Move> Moved)
{
    public sealed record Move(Entity Plant, int FromSlot, int ToSlot);

    public sealed record Removal(Entity Plant, string Reason);
}

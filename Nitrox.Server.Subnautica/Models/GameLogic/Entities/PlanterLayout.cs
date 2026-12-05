using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Slot ids count the big slots first, then the small ones (Planter.GetSlotByID). Big slot i stands over small slots 4i to 4i + 3,
///     and a plant in any of them takes the others (Planter.SetSlotOccupiedState).
/// </summary>
internal sealed record PlanterLayout(int BigSlots, int SmallSlots)
{
    public const int NO_SLOT = -1;

    private const int SMALL_SLOTS_PER_BIG_SLOT = 4;

    // WaterPark.planter and each LargeRoomWaterParkPlanter
    private static readonly PlanterLayout containment = new(4, 16);

    // The lengths of Planter.bigSlots and Planter.slots of each prefab
    private static readonly Dictionary<string, PlanterLayout> builtPlanters = new()
    {
        ["PlanterBox"] = new PlanterLayout(4, 16),
        ["PlanterPot"] = new PlanterLayout(1, 4),
        ["PlanterPot2"] = new PlanterLayout(1, 4),
        ["PlanterPot3"] = new PlanterLayout(1, 4),
        ["PlanterShelf"] = new PlanterLayout(0, 1),
        ["FarmingTray"] = new PlanterLayout(6, 24)
    };

    public static bool TryGet(Entity planter, [NotNullWhen(true)] out PlanterLayout? layout)
    {
        if (planter is PlanterEntity)
        {
            layout = containment;
            return true;
        }
        if (planter is not InventoryItemEntity && planter.TechType is NitroxTechType techType && builtPlanters.TryGetValue(techType.Name, out layout))
        {
            return true;
        }
        layout = null;
        return false;
    }

    public bool IsBig(int slotId) => slotId >= 0 && slotId < BigSlots;

    public bool Overlap(int slotId, int otherSlotId) => slotId == otherSlotId || Covers(slotId, otherSlotId) || Covers(otherSlotId, slotId);

    // As Planter.GetFreeSlotID gives one
    public int FreeSlot(IEnumerable<int> heldSlots, bool big)
    {
        List<int> held = heldSlots.ToList();
        int first = big ? 0 : BigSlots;
        int end = big ? BigSlots : BigSlots + SmallSlots;
        for (int slotId = first; slotId < end; slotId++)
        {
            if (!held.Any(heldSlot => Overlap(heldSlot, slotId)))
            {
                return slotId;
            }
        }
        return NO_SLOT;
    }

    private bool Covers(int bigSlotId, int smallSlotId) => IsBig(bigSlotId) && smallSlotId >= BigSlots && (smallSlotId - BigSlots) / SMALL_SLOTS_PER_BIG_SLOT == bigSlotId;
}

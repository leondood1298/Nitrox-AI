using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     The slots of a planter as the game lays them out. A slot id counts the big slots first, then the small ones
///     (<c>Planter.GetSlotByID</c>). A big slot stands over four small ones: big slot i over small slots 4i to 4i + 3,
///     and a plant in any of them takes the others (<c>Planter.SetSlotOccupiedState</c>), so a large and a small plant
///     never share that ground.
/// </summary>
internal sealed record PlanterLayout(int BigSlots, int SmallSlots)
{
    public const int NO_SLOT = -1;

    private const int SMALL_SLOTS_PER_BIG_SLOT = 4;

    /// <summary>
    ///     The planter of an alien containment, and each of the two in a large room's containment
    ///     (<c>WaterPark.planter</c>, <c>LargeRoomWaterParkPlanter</c>). The server knows them as <see cref="PlanterEntity" />.
    /// </summary>
    private static readonly PlanterLayout containment = new(4, 16);

    /// <summary>
    ///     The planters a player builds, by their TechType: the lengths of <c>Planter.bigSlots</c> and <c>Planter.slots</c>
    ///     of each prefab (game build 83031). The shelf takes one small plant only.
    /// </summary>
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
        // An item is no planter, whatever it is named
        if (planter is not InventoryItemEntity && planter.TechType is NitroxTechType techType && builtPlanters.TryGetValue(techType.Name, out layout))
        {
            return true;
        }
        layout = null;
        return false;
    }

    public bool IsBig(int slotId) => slotId >= 0 && slotId < BigSlots;

    /// <summary>
    ///     Whether plants in the two slots would stand on the same ground.
    /// </summary>
    public bool Overlap(int slotId, int otherSlotId) => slotId == otherSlotId || Covers(slotId, otherSlotId) || Covers(otherSlotId, slotId);

    /// <summary>
    ///     The first slot of the size asked for that no plant in <paramref name="heldSlots" /> stands on, as the game gives
    ///     one (<c>Planter.GetFreeSlotID</c>), or <see cref="NO_SLOT" /> when there is none.
    /// </summary>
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

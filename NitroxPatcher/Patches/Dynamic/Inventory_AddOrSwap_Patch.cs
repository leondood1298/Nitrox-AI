using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game's drop of an item on an equipment slot (a charger, a reactor, a vehicle's modules, the Cyclops's upgrade
///     console or decoy tube), also reached by dropping on an item in a slot and by clicking an item to equip it. It swaps
///     with what the slot holds, unless that arrived from another player a moment ago (see <see cref="SlotSwapGuard" />).
/// </summary>
public sealed partial class Inventory_AddOrSwap_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => Inventory.AddOrSwap(default(InventoryItem), default(Equipment), default(string)));

    public static bool Prefix(InventoryItem itemA, Equipment equipmentB, string slotB, ref bool __result)
    {
        if (itemA == null || !itemA.item || equipmentB == null)
        {
            return true;
        }
        string slot = slotB;
        if (string.IsNullOrEmpty(slot))
        {
            // As the game picks the slot when none is given
            equipmentB.GetCompatibleSlot(TechData.GetEquipmentType(itemA.item.GetTechType()), out slot);
        }
        if (string.IsNullOrEmpty(slot) || !equipmentB.equipment.TryGetValue(slot, out InventoryItem occupant) || !SlotSwapGuard.RefusesSwap(occupant, itemA))
        {
            return true;
        }
        __result = false;
        return false;
    }
}

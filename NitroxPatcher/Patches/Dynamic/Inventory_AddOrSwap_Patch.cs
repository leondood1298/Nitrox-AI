using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Refuses swapping an item into an equipment slot whose item arrived from a remote player a moment ago (see <see cref="SlotSwapGuard" />).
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

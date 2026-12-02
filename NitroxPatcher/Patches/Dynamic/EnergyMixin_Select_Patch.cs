using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game's battery swap of a tool or vehicle (the battery menu): it takes out the battery in the slot and puts the
///     chosen one in, unless the one in the slot arrived from another player a moment ago (see <see cref="SlotSwapGuard" />).
/// </summary>
public sealed partial class EnergyMixin_Select_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((EnergyMixin t) => t.Select(default(InventoryItem)));

    public static bool Prefix(EnergyMixin __instance, InventoryItem item)
    {
        // Taking a battery out without putting one in is no swap: the player chose that battery
        if (item == null || __instance.batterySlot == null)
        {
            return true;
        }
        return !SlotSwapGuard.RefusesSwap(__instance.batterySlot.storedItem, item);
    }
}

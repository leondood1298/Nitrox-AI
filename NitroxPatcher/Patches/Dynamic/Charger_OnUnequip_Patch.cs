using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Charger_OnUnequip_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Charger t) => t.OnUnequip(default, default));

    public static void Postfix(Charger __instance)
    {
        // For the player using the charger, the game closes the lid in Charger.OnCloseCallback when the PDA closes.
        if (Inventory.main.usedStorage.Contains(__instance.equipment))
        {
            return;
        }
        if (__instance.opened && !__instance.HasChargables())
        {
            __instance.opened = false;
            __instance.sequence.Reset();
            __instance.animator.SetBool(__instance.animParamOpen, value: false);
            __instance.ToggleUI(active: false);
        }
    }
}

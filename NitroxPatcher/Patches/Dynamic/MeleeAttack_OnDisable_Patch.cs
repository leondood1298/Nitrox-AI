using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The void Ghost Leviathan's attack holds an Animator of another asset bundle, not one of its own; at quit that
///     Animator is destroyed first, and MeleeAttack.OnDisable, which sets it unconditionally, threw once per Ghost in every
///     game holding Ghosts. With the Animator gone, the rest of OnDisable is done without it.
/// </summary>
public sealed partial class MeleeAttack_OnDisable_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MeleeAttack t) => t.OnDisable());

    public static bool Prefix(MeleeAttack __instance)
    {
        if (__instance.animator)
        {
            return true;
        }
        BehaviourUpdateUtils.Deregister(__instance);
        __instance.wasBiting = false;
        return false;
    }
}

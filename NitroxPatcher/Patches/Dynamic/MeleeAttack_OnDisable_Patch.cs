using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The void Ghost Leviathan's attack uses an Animator of another asset bundle, destroyed first at quit, which
///     MeleeAttack.OnDisable sets unconditionally. Without the Animator, the rest of OnDisable is done here.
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

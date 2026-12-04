using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Reports a fire growing back, which the game does in Fire.ManagedUpdate without going through Fire.Douse.
/// </summary>
public sealed partial class Fire_ManagedUpdate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Fire t) => t.ManagedUpdate());

    public static void Prefix(Fire __instance, out float __state)
    {
        __state = __instance.livemixin.health;
    }

    public static void Postfix(Fire __instance, float __state)
    {
        if (__instance.livemixin.health > __state)
        {
            Resolve<Fires>().OnRegrown(__instance);
        }
    }
}

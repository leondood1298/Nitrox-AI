using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Oxygen_AddOxygen_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Oxygen t) => t.AddOxygen(default(float)));

    public static void Prefix(Oxygen __instance, out float __state)
    {
        __state = __instance.oxygenAvailable;
    }

    public static void Postfix(Oxygen __instance, float __state)
    {
        Resolve<OxygenTanks>().Changed(__instance, __state);
    }
}

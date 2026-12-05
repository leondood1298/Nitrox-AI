using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the client simulating a Lifepod cell refills it (RegeneratePowerSource) and broadcasts its level.
/// </summary>
public sealed partial class PowerSource_SetPower_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.SetPower(default));

    public static bool Prefix(PowerSource __instance) => Resolve<BasePowerSources>().SetsPowerHere(__instance);

    public static void Postfix(PowerSource __instance, bool __runOriginal)
    {
        if (__runOriginal)
        {
            Resolve<BasePowerSources>().BroadcastIfSimulatedCell(__instance);
        }
    }
}

using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Lets only the player simulating the Lifepod refill its power cells (see RegeneratePowerSource.Start).
/// </summary>
public sealed partial class PowerSource_SetPower_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.SetPower(default));

    public static bool Prefix(PowerSource __instance)
    {
        return !__instance.IsPowerSimulatedElsewhere();
    }
}

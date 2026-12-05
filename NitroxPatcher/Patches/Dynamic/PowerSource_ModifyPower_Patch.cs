using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Reports energy drawn from a base power source another client simulates. The game leaves a source's level alone in
///     modes without power requirement, so the prefix applies what a source simulated by a Creative player generates.
/// </summary>
public sealed partial class PowerSource_ModifyPower_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.ModifyPower(default, out Reflect.Ref<float>.Field));

    public static bool Prefix(PowerSource __instance, float amount, ref float consumed, ref bool __result, out float __state)
    {
        __state = __instance.power;
        return !Resolve<BasePowerSources>().TryGenerateWithoutPowerRequirement(__instance, amount, ref consumed, ref __result);
    }

    public static void Postfix(PowerSource __instance, float __state) => Resolve<BasePowerConsumptionForwarder>().SourceLevelChanged(__instance, __state);
}

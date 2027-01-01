using System.Reflection;
using Mathf = UnityEngine.Mathf;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Most devices of a power network run on every client, but only the one simulating its owner (see <see cref="PowerExtensions.TryGetPowerOwnerNitroxId"/>)
/// changes the power of its sources, which <see cref="PowerSource_UpdateConnectionCallback_Patch"/> broadcasts.
/// The Lifepod's cells also refill on every client, through <see cref="PowerSource.SetPower"/>.
/// </summary>
public sealed partial class PowerSource_ModifyPower_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.ModifyPower(default, out Reflect.Ref<float>.Field));

    public static void Prefix(PowerSource __instance, out float __state)
    {
        __state = __instance.power;
    }

    public static void Postfix(PowerSource __instance, float amount, float __state)
    {
        // In Creative the game adds nothing, but players in Survival depend on this source too
        bool isMissingPower = amount > 0f && !GameModeUtils.RequiresPower();
        if (__instance.power == __state && !isMissingPower)
        {
            return;
        }

        if (__instance.IsPowerSimulatedElsewhere())
        {
            // The device already has its answer
            __instance.power = __state;
        }
        else if (isMissingPower)
        {
            __instance.power = Mathf.Min(__instance.maxPower, __state + amount);
        }
    }
}

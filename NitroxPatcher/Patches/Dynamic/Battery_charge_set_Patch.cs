using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Reports a battery's charge after it was set, so that the server does not keep the charge from one step earlier.
/// </summary>
public sealed partial class Battery_charge_set_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Property((Battery t) => t.charge).SetMethod;

    public static void Prefix(Battery __instance, out float __state)
    {
        __state = __instance.charge;
    }

    public static void Postfix(Battery __instance, float __state)
    {
        if (!BatteryCharges.ShouldReport(__state, __instance.charge, __instance.capacity))
        {
            return;
        }
        // A vehicle's cells are reported by the client simulating the vehicle
        if (Resolve<Vehicles>().IsSimulatedElsewhere(__instance))
        {
            return;
        }
        Resolve<BatteryCharges>().Changed(__instance, __state);
    }
}

using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Reaper's hold calls LiveMixin.TakeDamage without a dealer, only on the client simulating the Reaper. Marks it as
///     our attack so <see cref="CreatureHealthManager" /> sends it to the client simulating the vehicle.
/// </summary>
public sealed partial class ReaperLeviathan_DamageVehicle_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ReaperLeviathan t) => t.DamageVehicle());

    public static void Prefix(ReaperLeviathan __instance, out bool __state)
    {
        __state = ReaperLeviathan_GrabVehicle_Patch.IsSimulatedLeviathan(__instance, out _);
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount++;
        }
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount--;
        }
    }
}

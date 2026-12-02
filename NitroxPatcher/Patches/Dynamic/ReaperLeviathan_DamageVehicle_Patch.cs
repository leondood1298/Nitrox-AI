using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Reaper's hold hurts the vehicle once a second without naming a dealer to LiveMixin.TakeDamage, and only in the game that
///     simulates the Reaper (the others cancel it, see ReaperLeviathanGrabVehicleProcessor): marks it as an attack of this game so
///     that <see cref="CreatureHealthManager" /> sends it to the vehicle's simulating player.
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

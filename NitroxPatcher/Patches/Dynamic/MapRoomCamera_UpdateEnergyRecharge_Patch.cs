using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Ensures camera charging from a dock only occurs on the player simulating the base, and reports the base power it draws to
/// whoever simulates the power sources (see <see cref="BasePowerConsumptionForwarder" />).
/// </summary>
public sealed partial class MapRoomCamera_UpdateEnergyRecharge_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.UpdateEnergyRecharge());

    public static bool Prefix(MapRoomCamera __instance, out bool __state)
    {
        __state = false;
        // Undocked, it only stops the charging sound
        if (!__instance.dockingPoint)
        {
            return true;
        }

        __state = __instance.dockingPoint.TryGetComponentInParent(out Base @base, true) && Resolve<BasePowerConsumptionForwarder>().EnterConsumerIfSimulated(@base);
        return __state;
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<BasePowerConsumptionForwarder>().ExitConsumer();
        }
    }
}

using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The game also drains a room's power here. Only the player simulating the base keeps the drain, which is reported to whoever simulates
/// the power sources (see <see cref="BasePowerConsumptionForwarder" />). The hologram and the scan go on for everyone.
/// </summary>
public sealed partial class MapRoomFunctionality_UpdateScanning_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomFunctionality t) => t.UpdateScanning());

    public static void Prefix(MapRoomFunctionality __instance, out bool __state)
    {
        __state = __instance.TryGetComponentInParent(out Base @base, true) && Resolve<BasePowerConsumptionForwarder>().EnterConsumerIfSimulated(@base);
        if (!__state)
        {
            // The drain comes a second after the last one
            __instance.timeLastPowerDrain = Time.time;
        }
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<BasePowerConsumptionForwarder>().ExitConsumer();
        }
    }
}

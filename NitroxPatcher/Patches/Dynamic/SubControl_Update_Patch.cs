using System.Reflection;
using NitroxClient.MonoBehaviours.Vehicles;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     SubControl.Update sets appliedThrottle from local input only; a Cyclops a remote player drives takes their throttle,
///     which its noise (<see cref="CyclopsNoiseManager.GetNoisePercent" />) and overheating warnings depend on.
/// </summary>
public sealed partial class SubControl_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SubControl t) => t.Update());

    public static void Postfix(SubControl __instance)
    {
        if (!__instance.appliedThrottle && __instance.TryGetComponent(out CyclopsMovementReplicator replicator) && replicator.ThrottleApplied)
        {
            __instance.appliedThrottle = true;
        }
    }
}

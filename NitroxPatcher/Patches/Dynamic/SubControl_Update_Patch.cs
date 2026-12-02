using System.Reflection;
using NitroxClient.MonoBehaviours.Vehicles;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     <see cref="SubControl.Update" /> sets <see cref="SubControl.appliedThrottle" /> from the local player's input only,
///     so a Cyclops another player drives was unthrottled in every other game: half its noise there
///     (<see cref="CyclopsNoiseManager.GetNoisePercent" />, which the noise bar shows and creatures simulated there hear)
///     and no engine overheating warnings for its passengers. The copy takes the pilot's throttle.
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

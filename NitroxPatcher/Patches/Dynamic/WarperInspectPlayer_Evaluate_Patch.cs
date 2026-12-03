using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Warper comes to inspect the nearest player it can inspect, not only its simulating player
///     (<see cref="CreaturePlayers" />, <see cref="WarperInspectPlayer_StartPerform_Patch" />,
///     <see cref="WarperInspectPlayer_Perform_Patch" />).
/// </summary>
public sealed partial class WarperInspectPlayer_Evaluate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarperInspectPlayer t) => t.Evaluate(default, default));

    public static bool Prefix(WarperInspectPlayer __instance, ref float __result)
    {
        __result = InspectedPlayer(__instance) ? __instance.GetEvaluatePriority() : 0f;
        return false;
    }

    /// <returns>The nearest player the Warper can inspect (in reach, seen, not too infected), or null.</returns>
    public static GameObject? InspectedPlayer(WarperInspectPlayer inspect)
    {
        return CreaturePlayers.NearestAttackable(Resolve<PlayerManager>(), inspect.transform.position, inspect.maxDistance, inspect.GetCanInspect);
    }
}

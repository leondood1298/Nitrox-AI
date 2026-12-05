using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// A Warper inspects the nearest player it can, not only the simulating client's player
public sealed partial class WarperInspectPlayer_Evaluate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarperInspectPlayer t) => t.Evaluate(default, default));

    public static bool Prefix(WarperInspectPlayer __instance, ref float __result)
    {
        __result = InspectedPlayer(__instance) ? __instance.GetEvaluatePriority() : 0f;
        return false;
    }

    // In reach, seen and not too infected
    public static GameObject? InspectedPlayer(WarperInspectPlayer inspect)
    {
        return CreaturePlayers.NearestAttackable(Resolve<PlayerManager>(), inspect.transform.position, inspect.maxDistance, inspect.GetCanInspect);
    }
}

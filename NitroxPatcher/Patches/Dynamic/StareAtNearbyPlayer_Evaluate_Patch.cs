using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// A creature stares at any player within reach, not only the simulating client's player
public sealed partial class StareAtNearbyPlayer_Evaluate_Patch : NitroxPatch, IDynamicPatch
{
    // The game's PlayerDistanceTracker.distanceToPlayer < 4
    public const float STARE_DISTANCE = 4f;

    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((StareAtNearbyPlayer t) => t.Evaluate(default, default));

    public static bool Prefix(StareAtNearbyPlayer __instance, ref float __result)
    {
        __result = StaredAtPlayer(__instance) ? __instance.GetEvaluatePriority() : 0f;
        return false;
    }

    public static GameObject? StaredAtPlayer(StareAtNearbyPlayer stare)
    {
        return CreaturePlayers.NearestAttackable(Resolve<PlayerManager>(), stare.transform.position, STARE_DISTANCE - 0.0001f);
    }
}

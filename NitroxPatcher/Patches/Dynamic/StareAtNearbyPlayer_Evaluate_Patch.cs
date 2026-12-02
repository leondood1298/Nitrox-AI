using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A creature stares at any player who comes within reach, not only at its simulating player
///     (<see cref="CreaturePlayers" />, <see cref="StareAtNearbyPlayer_Perform_Patch" />).
/// </summary>
public sealed partial class StareAtNearbyPlayer_Evaluate_Patch : NitroxPatch, IDynamicPatch
{
    /// <summary>
    ///     StareAtNearbyPlayer.Evaluate: within this distance (PlayerDistanceTracker.distanceToPlayer &lt; 4).
    /// </summary>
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

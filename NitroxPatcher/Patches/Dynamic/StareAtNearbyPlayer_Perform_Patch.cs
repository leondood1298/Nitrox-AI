using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// Turns the creature to the player it stares at rather than to the local player's view
public sealed partial class StareAtNearbyPlayer_Perform_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((StareAtNearbyPlayer t) => t.Perform(default, default, default));

    public static bool Prefix(StareAtNearbyPlayer __instance, float deltaTime)
    {
        // Until the action ends, the game keeps turning to its player even out of reach: the nearest one then
        GameObject? player = StareAtNearbyPlayer_Evaluate_Patch.StaredAtPlayer(__instance) ??
                             CreaturePlayers.NearestAttackable(Resolve<PlayerManager>(), __instance.transform.position, float.MaxValue);
        if (!player)
        {
            return false;
        }
        Transform stareTransform = __instance.transform;
        Vector3 toEyes = CreaturePlayers.EyePosition(player) - stareTransform.position;
        if (toEyes.sqrMagnitude < 0.0001f)
        {
            return false;
        }
        stareTransform.rotation = Quaternion.Slerp(stareTransform.rotation, Quaternion.LookRotation(toEyes), deltaTime * 20f);
        return false;
    }
}

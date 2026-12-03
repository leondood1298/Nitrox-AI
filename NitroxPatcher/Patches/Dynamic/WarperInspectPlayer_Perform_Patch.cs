using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Warper swims to the player it inspects and warps out when that player comes too close, as the game does for its
///     own player (<see cref="WarperInspectPlayer_Evaluate_Patch" />).
/// </summary>
public sealed partial class WarperInspectPlayer_Perform_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarperInspectPlayer t) => t.Perform(default, default, default));

    public static bool Prefix(WarperInspectPlayer __instance, float time)
    {
        // The player it chose, or, once it went out of reach, the nearest one, as the game keeps on with its own player
        GameObject? player = WarperInspectPlayer_Evaluate_Patch.InspectedPlayer(__instance) ??
                             CreaturePlayers.NearestAttackable(Resolve<PlayerManager>(), __instance.transform.position, float.MaxValue);
        if (!player)
        {
            return false;
        }

        // The game's WarperInspectPlayer.Perform with that player
        Transform target = player.transform;
        Vector3 toPlayer = target.position - __instance.transform.position;
        float distance = toPlayer.magnitude;
        if (distance < __instance.warpOutDistance)
        {
            __instance.warper.WarpOut();
            return false;
        }
        if (time <= __instance.timeNextSwim)
        {
            return false;
        }
        if (distance > __instance.inspectDistance)
        {
            __instance.swimBehaviour.SwimTo(target.position, toPlayer.normalized, __instance.swimVelocity);
            return false;
        }
        Transform warperTransform = __instance.transform;
        __instance.swimBehaviour.SwimTo(warperTransform.position - warperTransform.forward * __instance.backDir, toPlayer.normalized, __instance.backVel);
        return false;
    }
}

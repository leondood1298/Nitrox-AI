using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Takes the nearest valid player, local or remote, as the Sea Dragon does (<see cref="SeaDragonAggressiveTowardsSharks_GetAggressionTarget_Patch" />).
/// </summary>
public sealed partial class AggressiveWhenSeePlayer_GetAggressionTarget_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AggressiveWhenSeePlayer t) => t.GetAggressionTarget());

    public static bool Prefix(AggressiveWhenSeePlayer __instance, ref GameObject __result)
    {
        if (Time.time <= __instance.timeLastPlayerAttack + __instance.playerAttackInterval)
        {
            return true;
        }

        // Both the local player and remote players' bodies carry this target type
        IEcoTarget ecoTarget = EcoRegionManager.main.FindNearestTarget(RemotePlayer.PLAYER_ECO_TARGET_TYPE, __instance.transform.position, __instance.isTargetValidFilter,
                                                                       __instance.maxSearchRings);
        if (ecoTarget != null && __instance.IsTargetValid(ecoTarget.GetGameObject()))
        {
            __result = ecoTarget.GetGameObject();
            return false;
        }

        // No player: the game's own method, past its player check
        float timeLastPlayerAttack = __instance.timeLastPlayerAttack;
        __instance.timeLastPlayerAttack = Time.time;
        __result = __instance.GetAggressionTarget();
        __instance.timeLastPlayerAttack = timeLastPlayerAttack;
        return false;
    }
}

using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A creature that prefers attacking players (every playerAttackInterval since it last bit one) took only its
///     simulating player, even with another player nearer: it takes the nearest valid player now, as the Sea Dragon does
///     (<see cref="SeaDragonAggressiveTowardsSharks_GetAggressionTarget_Patch" />).
/// </summary>
public sealed partial class AggressiveWhenSeePlayer_GetAggressionTarget_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AggressiveWhenSeePlayer t) => t.GetAggressionTarget());

    public static bool Prefix(AggressiveWhenSeePlayer __instance, ref GameObject __result)
    {
        if (Time.time <= __instance.timeLastPlayerAttack + __instance.playerAttackInterval)
        {
            // The game's own method goes on to the targets of its kind
            return true;
        }

        // Players are marked with this target type, this game's own as well as the others' bodies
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

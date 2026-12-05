using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A bite on a remote player's body counts as a bite on a player (<see cref="AggressiveWhenSeePlayer_GetAggressionTarget_Patch" />).
/// </summary>
public sealed partial class AggressiveWhenSeePlayer_OnMeleeAttack_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AggressiveWhenSeePlayer t) => t.OnMeleeAttack(default(GameObject)));

    public static void Postfix(AggressiveWhenSeePlayer __instance, GameObject target)
    {
        if (target && target.GetComponent<RemotePlayerIdentifier>())
        {
            __instance.timeLastPlayerAttack = Time.time;
        }
    }
}

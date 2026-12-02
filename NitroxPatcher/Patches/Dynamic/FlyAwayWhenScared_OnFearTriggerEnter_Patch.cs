using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Skyray flies away from another player coming close as from this game's player: the game only checks its own
///     player (and leviathans).
/// </summary>
public sealed partial class FlyAwayWhenScared_OnFearTriggerEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FlyAwayWhenScared t) => t.OnFearTriggerEnter(default(Collider)));

    public static void Postfix(FlyAwayWhenScared __instance, Collider collider)
    {
        if (!__instance.enabled || !collider || GameModeUtils.IsInvisible())
        {
            return;
        }
        GameObject entering = collider.attachedRigidbody ? collider.attachedRigidbody.gameObject : collider.gameObject;
        // As for this game's player: not while inside a base, a Cyclops or the Lifepod
        if (!entering.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) || !remotePlayerIdentifier.RemotePlayer.CanBeAttacked())
        {
            return;
        }
        __instance.creatureFear.SetTarget(entering, 100f);
        __instance.creature.Scared.Add(1f);
        __instance.creature.TryStartAction(__instance);
    }
}

using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Skyray flies away from a remote player coming close as from the local player: the game only checks its own player.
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
        // As for the local player: not while inside a base, a Cyclops or the Lifepod
        if (!entering.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) || !remotePlayerIdentifier.RemotePlayer.CanBeAttacked())
        {
            return;
        }
        __instance.creatureFear.SetTarget(entering, 100f);
        __instance.creature.Scared.Add(1f);
        __instance.creature.TryStartAction(__instance);
    }
}

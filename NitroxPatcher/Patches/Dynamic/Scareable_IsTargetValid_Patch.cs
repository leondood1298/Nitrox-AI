using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A player who cannot be attacked (in a base, Cyclops or Lifepod) frightens no fish, whichever game they play: the
///     game only checks its own player.
/// </summary>
public sealed partial class Scareable_IsTargetValid_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Scareable t) => t.IsTargetValid(default(IEcoTarget)));

    public static void Postfix(IEcoTarget ecoTarget, ref bool __result)
    {
        if (!__result || ecoTarget == null)
        {
            return;
        }
        GameObject targetObject = ecoTarget.GetGameObject();
        if (targetObject && targetObject.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) && !remotePlayerIdentifier.RemotePlayer.CanBeAttacked())
        {
            __result = false;
        }
    }
}

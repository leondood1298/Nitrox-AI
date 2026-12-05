using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A remote player's death animation raises this event too, which would cut the local screen to black (uGUI_PlayerDeath.main).
/// </summary>
public sealed partial class PlayerAnimationEventManager_DeathCut_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerAnimationEventManager t) => t.DeathCut());

    public static bool Prefix(PlayerAnimationEventManager __instance)
    {
        return !__instance.GetComponentInParent<RemotePlayerIdentifier>(true);
    }
}

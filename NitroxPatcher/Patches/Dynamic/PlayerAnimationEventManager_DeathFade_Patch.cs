using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A remote player's body is a copy of the local one, so its death animations (drowning, burning and the other
///     deaths) raise this animation event too, and the game then fades the local screen out through
///     uGUI_PlayerDeath.main.
/// </summary>
public sealed partial class PlayerAnimationEventManager_DeathFade_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerAnimationEventManager t) => t.DeathFade());

    public static bool Prefix(PlayerAnimationEventManager __instance)
    {
        return !__instance.GetComponentInParent<RemotePlayerIdentifier>(true);
    }
}

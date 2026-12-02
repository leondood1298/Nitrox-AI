using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A remote player's body is a copy of the local one, so its death animations (explosion_death,
///     player_view_reaper_attack) raise this animation event too, and the game then cuts the local screen to black
///     through uGUI_PlayerDeath.main.
/// </summary>
public sealed partial class PlayerAnimationEventManager_DeathCut_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerAnimationEventManager t) => t.DeathCut());

    public static bool Prefix(PlayerAnimationEventManager __instance)
    {
        return !__instance.GetComponentInParent<RemotePlayerIdentifier>(true);
    }
}

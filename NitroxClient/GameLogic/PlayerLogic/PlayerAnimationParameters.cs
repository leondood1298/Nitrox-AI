using System.Collections.Generic;
using Nitrox.Model.GameLogic.PlayerAnimation;

namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     Player animator parameters copied to remote players. Movement, the held item and being underwater are synced by other means.
/// </summary>
public static class PlayerAnimationParameters
{
    // The game sets these on the local player every frame, so remote copies only have to follow
    public static IReadOnlyDictionary<AnimChangeType, string> Switches { get; } = new Dictionary<AnimChangeType, string>
    {
        [AnimChangeType.USING_PDA] = "using_pda",
        [AnimChangeType.USING_TOOL] = "using_tool",
        [AnimChangeType.USING_TOOL_ALT] = "using_tool_alt",
        [AnimChangeType.JUMPING] = "jump",
        [AnimChangeType.BASHING] = "bash",
        [AnimChangeType.DIVING] = "diving",
        [AnimChangeType.DIVING_LAND] = "diving_land",
        [AnimChangeType.GRABBED] = "grab",
        [AnimChangeType.BLEEDER_ATTACHED] = "bleeder",
        // ArmsController.InstallAnimationRules' ConditionRules are switched off on remote players' bodies
        [AnimChangeType.ON_SURFACE] = "on_surface",
        [AnimChangeType.STASIS_RIFLE_CHARGED] = "charged_stasisrifle",
        [AnimChangeType.DIVE_REEL_OUT_OF_AMMO] = "divereel_outofammo",
        [AnimChangeType.EXOSUIT_USE_LEFT] = "exosuit_use_left",
        [AnimChangeType.EXOSUIT_USE_RIGHT] = "exosuit_use_right"
    };

    // Set by Player.OnKill and DiveReel.UpdateEquipped, and sent by patches on these
    public static IReadOnlyDictionary<AnimChangeType, string> Triggers { get; } = new Dictionary<AnimChangeType, string>
    {
        [AnimChangeType.DEATH] = "player_death",
        [AnimChangeType.DEATH_FIRE] = "player_death_fire",
        [AnimChangeType.DEATH_EXPLOSION] = "player_death_explosion",
        [AnimChangeType.DIVE_REEL_RESET] = "divereel_reset"
    };
}

using Nitrox.Model.GameLogic.PlayerAnimation;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
/// Broadcasts and stores the animation state of a player
/// </summary>
internal sealed class AnimationChangeEventProcessor : IAuthPacketProcessor<AnimationChangeEvent>
{
    public async Task Process(AuthProcessorContext context, AnimationChangeEvent packet)
    {
        PlayerAnimation animation = packet.Animation;
        if (animation.Type == AnimChangeType.UNDERWATER)
        {
            // Joining players use this one animation to decide whether the player is swimming
            context.Sender.PlayerContext.Animation = animation;
        }
        AnimationChangeEvent announcement = new(context.Sender.SessionId, animation);
        if (animation.State == AnimChangeState.ON && IsLasting(animation.Type))
        {
            context.Sender.LastingAnimations[animation.Type] = announcement;
        }
        else
        {
            context.Sender.LastingAnimations.Remove(animation.Type);
        }
        await context.SendToOthersAsync(announcement);
    }

    private static bool IsLasting(AnimChangeType type) => type is AnimChangeType.USING_PDA or AnimChangeType.USING_TOOL or AnimChangeType.USING_TOOL_ALT or AnimChangeType.BLEEDER_ATTACHED
                                                              or AnimChangeType.ON_SURFACE or AnimChangeType.STASIS_RIFLE_CHARGED or AnimChangeType.DIVE_REEL_OUT_OF_AMMO
                                                              or AnimChangeType.EXOSUIT_USE_LEFT or AnimChangeType.EXOSUIT_USE_RIGHT;
}

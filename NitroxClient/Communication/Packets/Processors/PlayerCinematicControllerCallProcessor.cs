using System.Collections.Generic;
using System.Threading.Tasks;
using Nitrox.Model.Logger;
using Nitrox.Model.Packets.Core;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.BedSync;
using NitroxClient.MonoBehaviours.CinematicController;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PlayerCinematicControllerCallProcessor(PlayerManager playerManager, LocalPlayer localPlayer) : IClientPacketProcessor<PlayerCinematicControllerCall>
{
    private readonly PlayerManager playerManager = playerManager;
    private readonly LocalPlayer localPlayer = localPlayer;

    public Task Process(ClientProcessorContext context, PlayerCinematicControllerCall packet)
    {
        if (!playerManager.TryFind(packet.SessionId, out RemotePlayer remotePlayer))
        {
            return Task.CompletedTask;
        }

        // While a remote player is marked as in a cinematic, movement packets no longer restore their normal
        // animations. Every path that cannot play or finish the cinematic must therefore leave that mark cleared, or
        // the player stays frozen until they disconnect.
        if (!TryPlay(packet, remotePlayer) && !packet.StartPlaying)
        {
            EndCinematicState(remotePlayer);
        }
        return Task.CompletedTask;
    }

    /// <returns>False when the cinematic could not be started or ended on its controller.</returns>
    private bool TryPlay(PlayerCinematicControllerCall packet, RemotePlayer remotePlayer)
    {
        if (!NitroxEntity.TryGetObjectFrom(packet.ControllerID, out GameObject gameObject))
        {
            Log.Warn($"Could not find entity with ID {packet.ControllerID} for cinematic");
            return false;
        }
        if (!remotePlayer.Body || !remotePlayer.Body.activeInHierarchy)
        {
            return false;
        }

        if (gameObject.TryGetComponent(out RemoteBedController bedController))
        {
            if (packet.StartPlaying)
            {
                BeginCinematicState(remotePlayer);
                try
                {
                    bedController.StartBedAnimation(remotePlayer, packet.Key);
                }
                catch
                {
                    EndCinematicState(remotePlayer);
                    throw;
                }
                return true;
            }
            try
            {
                bedController.EndBedAnimation(remotePlayer, packet.Key);
            }
            finally
            {
                EndCinematicState(remotePlayer);
            }
            return true;
        }

        if (!remotePlayer.AnimationController || IsLocalIntroPlaying(gameObject))
        {
            return false;
        }
        if (!MultiplayerCinematicReference.TryFindController(gameObject, packet.Key, packet.ControllerNameHash, out PlayerCinematicController cinematicController))
        {
            Log.WarnOnce($"Skipped a remote cinematic {packet.Key} of entity {packet.ControllerID}, which has no such controller here");
            return false;
        }
        MultiplayerCinematicController controller = MultiplayerCinematicController.EnsureFor(cinematicController);
        if (packet.StartPlaying)
        {
            if (packet.AnimationParameters != null && packet.AnimationParameters.Count > 0)
            {
                ApplyAnimationParameters(cinematicController, remotePlayer, packet.AnimationParameters);
            }
            BeginCinematicState(remotePlayer);
            try
            {
                controller.CallStartCinematicMode(remotePlayer);
            }
            catch
            {
                EndCinematicState(remotePlayer);
                throw;
            }
            return true;
        }

        try
        {
            controller.CallCinematicModeEnd(remotePlayer);
        }
        finally
        {
            EndCinematicState(remotePlayer);
        }
        return true;
    }

    /// <summary>
    ///     The local player's own intro plays in the Lifepod; another player's cinematics there would disturb it.
    /// </summary>
    private bool IsLocalIntroPlaying(GameObject entityObject) =>
        localPlayer.IntroCinematicMode is IntroCinematicMode.PLAYING or IntroCinematicMode.SINGLEPLAYER &&
        entityObject.TryGetComponentInParent(out EscapePod escapePod, true) && escapePod == EscapePod.main;

    private static void BeginCinematicState(RemotePlayer remotePlayer)
    {
        remotePlayer.InCinematic = true;
        if (remotePlayer.AnimationController)
        {
            remotePlayer.AnimationController.UpdatePlayerAnimations = false;
            // The game keeps this on for its own player every frame in ArmsController.Update, which does not run for
            // other players' bodies. Without it the body is moved through the cinematic in its walking pose.
            remotePlayer.AnimationController.ApplyCinematicsEnabled();
        }
    }

    private static void EndCinematicState(RemotePlayer remotePlayer)
    {
        remotePlayer.InCinematic = false;
        if (remotePlayer.AnimationController)
        {
            remotePlayer.AnimationController.UpdatePlayerAnimations = true;
        }
    }

    private static void ApplyAnimationParameters(PlayerCinematicController cinematicController, RemotePlayer remotePlayer, Dictionary<string, bool> animationParameters)
    {
        if (cinematicController.animator != null)
        {
            foreach (KeyValuePair<string, bool> animationParameter in animationParameters)
            {
                if (animationParameter.Key == "first_use" || animationParameter.Key == "cured")
                {
                    SafeAnimator.SetBool(cinematicController.animator, animationParameter.Key, animationParameter.Value);
                }
            }
        }
        Animator componentInChildren = remotePlayer.Body.GetComponentInChildren<Animator>();
        if (!componentInChildren || !componentInChildren.gameObject.activeInHierarchy)
        {
            return;
        }
        foreach (KeyValuePair<string, bool> animationParameter2 in animationParameters)
        {
            if (animationParameter2.Key == "using_tool_first" || animationParameter2.Key == "cured")
            {
                SafeAnimator.SetBool(componentInChildren, animationParameter2.Key, animationParameter2.Value);
            }
        }
    }
}

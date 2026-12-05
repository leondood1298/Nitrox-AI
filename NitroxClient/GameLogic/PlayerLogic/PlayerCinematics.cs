using System.Collections.Generic;
using Nitrox.Model.Core;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.MultiplayerSession;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic;

public class PlayerCinematics
{
    private readonly IPacketSender packetSender;
    private readonly LocalPlayer localPlayer;
    private readonly PlayerManager playerManager;
    private readonly IMultiplayerSession multiplayerSession;

    private IntroCinematicMode lastModeToSend = IntroCinematicMode.NONE;

    // The remote player whose character plays the second seat of our intro
    private RemotePlayer? introPartner;

    public SessionId? IntroCinematicPartnerId = null;

    /// <summary>
    /// Some cinematics should not be played. Example the intro as it's completely handled by a dedicated system.
    /// </summary>
    private readonly HashSet<string> blacklistedKeys = ["escapepod_intro", "reaper_attack"];

    public PlayerCinematics(IPacketSender packetSender, LocalPlayer localPlayer, PlayerManager playerManager, IMultiplayerSession multiplayerSession)
    {
        this.packetSender = packetSender;
        this.localPlayer = localPlayer;
        this.playerManager = playerManager;
        this.multiplayerSession = multiplayerSession;
    }

    public void StartCinematicMode(SessionId sessionId, NitroxId controllerID, int controllerNameHash, string key, Dictionary<string, bool> animationParameters = null)
    {
        if (!blacklistedKeys.Contains(key))
        {
            packetSender.Send(new PlayerCinematicControllerCall(sessionId, controllerID, controllerNameHash, key, true, animationParameters));
        }
    }

    public void EndCinematicMode(SessionId sessionId, NitroxId controllerID, int controllerNameHash, string key)
    {
        if (!blacklistedKeys.Contains(key))
        {
            packetSender.Send(new PlayerCinematicControllerCall(sessionId, controllerID, controllerNameHash, key, false));
        }
    }

    public bool IsUsedByOtherPlayer(PlayerCinematicController cinematicController)
    {
        return cinematicController &&
               cinematicController.TryGetComponent(out MultiplayerCinematicController multiplayerController) &&
               multiplayerController.IsRemoteCinematicActive();
    }

    public void SetLocalIntroCinematicMode(IntroCinematicMode introCinematicMode)
    {
        if (!localPlayer.SessionId.HasValue)
        {
            // A kicked client, or one that lost the server, plays on alone: its intro (skipped or played) still reads the mode
            if (multiplayerSession.CurrentState.CurrentStage == MultiplayerSessionConnectionStage.DISCONNECTED)
            {
                Log.Info($"No session: the intro mode {introCinematicMode} is only kept locally");
                localPlayer.IntroCinematicMode = introCinematicMode;
                return;
            }
            Log.Error($"{nameof(SessionId)} was null while setting IntroCinematicMode to {introCinematicMode}");
            return;
        }

        if (localPlayer.IntroCinematicMode == introCinematicMode)
        {
            return;
        }

        localPlayer.IntroCinematicMode = introCinematicMode;

        // This method can be called before client is joined. To prevent sending as an unauthenticated packet we delay it.
        if (Multiplayer.Joined)
        {
            packetSender.Send(new SetIntroCinematicMode(localPlayer.SessionId.Value, introCinematicMode));
            return;
        }

        if (lastModeToSend == IntroCinematicMode.NONE)
        {
            Multiplayer.OnLoadingComplete += SendModeSetBeforeJoining;
        }

        lastModeToSend = introCinematicMode;
    }

    // Not through SetLocalIntroCinematicMode, which would send nothing as the local mode is already set
    private void SendModeSetBeforeJoining()
    {
        Multiplayer.OnLoadingComplete -= SendModeSetBeforeJoining;
        IntroCinematicMode mode = lastModeToSend;
        lastModeToSend = IntroCinematicMode.NONE;
        if (mode == IntroCinematicMode.NONE || !localPlayer.SessionId.HasValue)
        {
            return;
        }
        packetSender.Send(new SetIntroCinematicMode(localPlayer.SessionId.Value, mode));
    }

    // The remote player's character is animated and placed by the intro (IntroCinematicUpdater), mirrored
    public void StartIntroWithPartner(RemotePlayer partner)
    {
        introPartner = partner;
        partner.PlayerModel.transform.localScale = new Vector3(-1, 1, 1);
        partner.ArmsController.enabled = false;
        partner.AnimationController.UpdatePlayerAnimations = false;
        partner.AnimationController.ApplyCinematicsEnabled();
        partner.AnimationController["escapepod_intro"] = true;

        IntroCinematicUpdater.Partner = partner;
        partner.Body.AddComponent<IntroCinematicUpdater>();
    }

    public void EndIntroWithPartner()
    {
        RemotePlayer partner = introPartner;
        introPartner = null;
        // A partner who left has no character any more
        if (partner == null || !playerManager.Find(partner.SessionId).HasValue)
        {
            return;
        }

        IntroCinematicUpdater introCinematicUpdater = partner.Body.GetComponent<IntroCinematicUpdater>();
        if (introCinematicUpdater)
        {
            Object.DestroyImmediate(introCinematicUpdater);
            IntroCinematicUpdater.Partner = null;
        }

        partner.PlayerModel.transform.localScale = new Vector3(1, 1, 1);
        partner.AnimationController["escapepod_intro"] = false;
        partner.ArmsController.enabled = true;
        partner.AnimationController.UpdatePlayerAnimations = true;
    }

    // The paired partner may have chosen to play alone after we began the intro with them
    public void RemoteIntroModeChanged(SessionId sessionId, IntroCinematicMode mode)
    {
        if (IsPartnerPlayingAlone(introPartner?.SessionId, sessionId, mode))
        {
            Log.Info($"The intro partner {sessionId} plays the intro alone; this game plays on without it");
            EndIntroWithPartner();
        }
    }

    internal static bool IsPartnerPlayingAlone(SessionId? partnerId, SessionId sessionId, IntroCinematicMode mode)
    {
        return mode == IntroCinematicMode.SINGLEPLAYER && partnerId.HasValue && partnerId.Value.Equals(sessionId);
    }
}

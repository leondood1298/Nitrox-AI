using System.Collections.Generic;
using Nitrox.Model.Core;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.CinematicController;

public class MultiplayerCinematicController : MonoBehaviour
{
    private readonly Dictionary<SessionId, RemotePlayerCinematicController> controllerBySessionId = new();

    private CinematicControllerPrefab controllerPrefab;
    private PlayerCinematicController playerController;

    public void CallStartCinematicMode(RemotePlayer player)
    {
        if (!playerController.cinematicModeActive) // Check if local player is occupying the animator.
        {
            GetController(player).StartCinematicMode(player);
        }
    }

    public void CallCinematicModeEnd(RemotePlayer player)
    {
        if (!playerController.cinematicModeActive) // Check if local player is occupying the animator.
        {
            GetController(player).OnPlayerCinematicModeEnd();
        }
    }

    public void CallAllCinematicModeEnd()
    {
        foreach (MultiplayerCinematicController controller in GetSameAnimatorControllers())
        {
            foreach (RemotePlayerCinematicController remoteController in controller.controllerBySessionId.Values)
            {
                remoteController.EndCinematicMode(true);
            }
        }
    }

    /// <summary>
    ///     Whether another player's cinematic plays on this controller or on one that shares its animator.
    /// </summary>
    public bool IsRemoteCinematicActive()
    {
        foreach (MultiplayerCinematicController controller in GetSameAnimatorControllers())
        {
            foreach (RemotePlayerCinematicController remoteController in controller.controllerBySessionId.Values)
            {
                if (remoteController.cinematicModeActive)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private RemotePlayerCinematicController GetController(RemotePlayer player)
    {
        if (controllerBySessionId.TryGetValue(player.SessionId, out RemotePlayerCinematicController controller))
        {
            return controller;
        }

        player.PlayerDisconnectEvent.AddHandler(gameObject, OnPlayerDisconnect);

        controller = CreateNewControllerForPlayer();
        controllerBySessionId.Add(player.SessionId, controller);
        return controller;
    }

    public void OnPlayerDisconnect(RemotePlayer player)
    {
        if (controllerBySessionId.TryGetValue(player.SessionId, out RemotePlayerCinematicController controller))
        {
            Destroy(controller);
            controllerBySessionId.Remove(player.SessionId);
        }
    }

    private RemotePlayerCinematicController CreateNewControllerForPlayer()
    {
        RemotePlayerCinematicController controller = gameObject.AddComponent<RemotePlayerCinematicController>();
        controllerPrefab.PopulateRemoteController(controller);

        return controller;
    }

    /// <summary>
    ///     This one and the others made under the same entity that play on its animator (a hatch's way in and out).
    /// </summary>
    private IEnumerable<MultiplayerCinematicController> GetSameAnimatorControllers()
    {
        Transform root = playerController.TryGetComponentInParent(out NitroxEntity entity, true) ? entity.transform : transform;
        foreach (MultiplayerCinematicController controller in root.GetComponentsInChildren<MultiplayerCinematicController>(true))
        {
            if (controller.playerController.animator == playerController.animator)
            {
                yield return controller;
            }
        }
    }

    /// <summary>
    ///     An object can hold several cinematics (a bulkhead's four), each with a controller of its own.
    /// </summary>
    public static MultiplayerCinematicController EnsureFor(PlayerCinematicController playerController)
    {
        foreach (MultiplayerCinematicController controller in playerController.GetComponents<MultiplayerCinematicController>())
        {
            if (controller.playerController == playerController)
            {
                return controller;
            }
        }
        return Initialize(playerController);
    }

    private static MultiplayerCinematicController Initialize(PlayerCinematicController playerController)
    {
        MultiplayerCinematicController mcp = playerController.gameObject.AddComponent<MultiplayerCinematicController>();
        mcp.controllerPrefab = new CinematicControllerPrefab(playerController);
        mcp.playerController = playerController;
        return mcp;
    }
}

public readonly struct CinematicControllerPrefab
{
    private readonly Transform animatedTransform;
    private readonly Transform endTransform;
    private readonly bool onlyUseEndTransformInVr;
    private readonly bool playInVr;
    private readonly string playerViewAnimationName;
    private readonly string playerViewInterpolateAnimParam;
    private readonly string animParam;
    private readonly string interpolateAnimParam;
    private readonly float interpolationTime;
    private readonly float interpolationTimeOut;
    private readonly string receiversAnimParam;
    private readonly GameObject[] animParamReceivers;
    private readonly bool interpolateDuringAnimation;
    private readonly Animator animator;

    // Currently we don't sync playerController.informGameObject but no problem could be found while testing.
    public CinematicControllerPrefab(PlayerCinematicController playerController)
    {
        animatedTransform = playerController.animatedTransform;
        endTransform = playerController.endTransform;
        onlyUseEndTransformInVr = playerController.onlyUseEndTransformInVr;
        playInVr = playerController.playInVr;
        playerViewAnimationName = playerController.playerViewAnimationName;
        playerViewInterpolateAnimParam = playerController.playerViewInterpolateAnimParam;
        animParam = playerController.animParam;
        interpolateAnimParam = playerController.interpolateAnimParam;
        interpolationTime = playerController.interpolationTime;
        interpolationTimeOut = playerController.interpolationTimeOut;
        receiversAnimParam = playerController.receiversAnimParam;
        animParamReceivers = playerController.animParamReceivers;
        interpolateDuringAnimation = playerController.interpolateDuringAnimation;
        animator = playerController.animator;
    }

    public void PopulateRemoteController(RemotePlayerCinematicController remoteController)
    {
        remoteController.animatedTransform = animatedTransform;
        remoteController.informGameObject = null;
        remoteController.endTransform = endTransform;
        remoteController.onlyUseEndTransformInVr = onlyUseEndTransformInVr;
        remoteController.playInVr = playInVr;
        remoteController.playerViewAnimationName = playerViewAnimationName;
        remoteController.playerViewInterpolateAnimParam = playerViewInterpolateAnimParam;
        remoteController.animParam = animParam;
        remoteController.interpolateAnimParam = interpolateAnimParam;
        remoteController.interpolationTime = interpolationTime;
        remoteController.interpolationTimeOut = interpolationTimeOut;
        remoteController.receiversAnimParam = receiversAnimParam;
        remoteController.animParamReceivers = animParamReceivers;
        remoteController.interpolateDuringAnimation = interpolateDuringAnimation;
        remoteController.animator = animator;
    }
}

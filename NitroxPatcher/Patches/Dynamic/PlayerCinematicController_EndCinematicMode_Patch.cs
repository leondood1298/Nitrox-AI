using System.Collections.Generic;
using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using NitroxClient.MonoBehaviours.Overrides;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Tells other players that the local player's cinematic ended when the game cuts it short (OnDisable, OnPlayerDeath):
///     a remote player in a cinematic ignores movement until told it is over.
/// </summary>
public sealed partial class PlayerCinematicController_EndCinematicMode_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerCinematicController t) => t.EndCinematicMode());

    private static readonly HashSet<int> announcedEnds = [];

    public static void MarkEndAnnounced(PlayerCinematicController controller) => announcedEnds.Add(controller.GetInstanceID());

    public static void Prefix(PlayerCinematicController __instance)
    {
        bool alreadyAnnounced = announcedEnds.Remove(__instance.GetInstanceID());

        // The game ignores this call when no cinematic is active; also skip while leaving the session (OnDisable)
        if (alreadyAnnounced || !__instance.cinematicModeActive || !Multiplayer.Joined)
        {
            return;
        }
        if (!__instance.TryGetComponentInParent(out NitroxEntity entity, true) || entity.gameObject.GetComponent<Bed>() || MultiplayerBench.IsBenchCinematic(__instance))
        {
            return;
        }
        LocalPlayer localPlayer = Resolve<LocalPlayer>();
        if (!localPlayer.SessionId.HasValue)
        {
            return;
        }

        int controllerNameHash = MultiplayerCinematicReference.GetIdentifier(__instance.gameObject, entity.gameObject);
        Resolve<PlayerCinematics>().EndCinematicMode(localPlayer.SessionId.Value, entity.Id, controllerNameHash, __instance.playerViewAnimationName);
    }
}

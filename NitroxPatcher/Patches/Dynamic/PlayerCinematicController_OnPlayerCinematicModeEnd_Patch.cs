using System.Reflection;
using Nitrox.Model.Helper;
using NitroxClient.Extensions;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using NitroxClient.MonoBehaviours.Overrides;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class PlayerCinematicController_OnPlayerCinematicModeEnd_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerCinematicController t) => t.OnPlayerCinematicModeEnd());

    public static void Prefix(PlayerCinematicController __instance)
    {
        if (__instance.cinematicModeActive && __instance.TryGetComponentInParent(out NitroxEntity component, includeInactive: true) && !component.gameObject.GetComponent<Bed>() && !MultiplayerBench.IsBenchCinematic(__instance) && Resolve<LocalPlayer>().SessionId.HasValue)
        {
            int hashCode = MultiplayerCinematicReference.GetIdentifier(__instance.gameObject, component.gameObject);
            Resolve<PlayerCinematics>().EndCinematicMode(Resolve<LocalPlayer>().SessionId.Value, component.Id, hashCode, __instance.playerViewAnimationName);
            // The game calls EndCinematicMode after this; that call must not announce the same end again.
            PlayerCinematicController_EndCinematicMode_Patch.MarkEndAnnounced(__instance);
        }
    }
}

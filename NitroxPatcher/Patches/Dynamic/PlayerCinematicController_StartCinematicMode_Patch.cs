using System.Collections.Generic;
using System.Reflection;
using Nitrox.Model.Helper;
using Nitrox.Model.Logger;
using NitroxClient.Extensions;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using NitroxClient.MonoBehaviours.Overrides;
using Story;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class PlayerCinematicController_StartCinematicMode_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerCinematicController t) => t.StartCinematicMode(null));

    public static void Prefix(PlayerCinematicController __instance, out bool __state)
    {
        MultiplayerCinematicController component = null;
        __state = !__instance.cinematicModeActive && Player.main && Player.main.gameObject.activeInHierarchy && __instance.TryGetComponent(out component) &&!__instance.GetComponentInParent<Bed>() && !MultiplayerBench.IsBenchCinematic(__instance) && __instance.TryGetComponentInParent<NitroxEntity>(out _, includeInactive: true) && Resolve<LocalPlayer>().SessionId.HasValue;
        if (__state)
        {
            component.CallAllCinematicModeEnd();
        }
    }

    /// <summary>
    ///     Announced only once the cinematic has started: in VR the game may skip it (SkipCinematic), and then no end
    ///     follows that would let the other players' copy of this player move again.
    /// </summary>
    public static void Postfix(PlayerCinematicController __instance, bool __state)
    {
        if (!__state || !__instance.cinematicModeActive || !__instance.TryGetComponentInParent(out NitroxEntity component2, includeInactive: true) || !Resolve<LocalPlayer>().SessionId.HasValue)
        {
            return;
        }
        int hashCode = MultiplayerCinematicReference.GetIdentifier(__instance.gameObject, component2.gameObject);
        Dictionary<string, bool> animationParameters = CaptureAnimationParameters(__instance, component2.gameObject);
        Resolve<PlayerCinematics>().StartCinematicMode(Resolve<LocalPlayer>().SessionId.Value, component2.Id, hashCode, __instance.playerViewAnimationName, animationParameters);
    }

    private static Dictionary<string, bool> CaptureAnimationParameters(PlayerCinematicController cinematicController, GameObject entityRoot)
    {
        Dictionary<string, bool> dictionary = new Dictionary<string, bool>();
        if (cinematicController.playerViewAnimationName == "precursor_deactivate_gun")
        {
            PrecursorDisableGunTerminal precursorDisableGunTerminal = FindTerminalComponent(entityRoot, cinematicController);
            if (precursorDisableGunTerminal)
            {
                bool value = StoryGoalManager.main != null && precursorDisableGunTerminal.onPlayerCuredGoal != null && StoryGoalManager.main.IsGoalComplete(precursorDisableGunTerminal.onPlayerCuredGoal.key);
                dictionary["first_use"] = precursorDisableGunTerminal.firstUse;
                dictionary["cured"] = value;
                dictionary["using_tool_first"] = precursorDisableGunTerminal.firstUse;
            }
        }
        return dictionary;
    }

    private static PrecursorDisableGunTerminal FindTerminalComponent(GameObject entityRoot, PlayerCinematicController cinematicController)
    {
        PrecursorDisableGunTerminal component = entityRoot.GetComponent<PrecursorDisableGunTerminal>();
        if (component)
        {
            return component;
        }
        component = entityRoot.GetComponentInChildren<PrecursorDisableGunTerminal>();
        if (component)
        {
            return component;
        }
        component = cinematicController.GetComponentInParent<PrecursorDisableGunTerminal>();
        if (component)
        {
            return component;
        }
        Log.Warn("Could not find PrecursorDisableGunTerminal component for gun terminal cinematic");
        return null;
    }
}

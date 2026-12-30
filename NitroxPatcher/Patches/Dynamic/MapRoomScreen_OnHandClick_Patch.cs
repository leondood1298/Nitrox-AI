using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours.Gui.HUD;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Only one player at a time can control a scanner room camera.
/// </summary>
public sealed partial class MapRoomScreen_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomScreen t) => t.OnHandClick(default));

    private static bool skipPrefix;

    public static bool Prefix(MapRoomScreen __instance, GUIHand guiHand)
    {
        if (skipPrefix)
        {
            return true;
        }

        // The screen only looks for a camera when the player enters the base, and other players may have been using all of them
        if (__instance.currentIndex == -1)
        {
            __instance.OnCurrentSubChanged(Player.main.currentSub);
        }

        // The camera the click is about to control
        MapRoomCamera camera = __instance.FindCamera();
        if (!camera && MapRoomCamera.cameras.Exists(MapRoomCamera_CanBeControlled_Patch.IsControlledByAnotherPlayer))
        {
            __instance.gameObject.AddComponent<DenyOwnershipHand>();
            return false;
        }
        if (!camera || !camera.TryGetIdOrWarn(out NitroxId id) || Resolve<SimulationOwnership>().HasExclusiveLock(id))
        {
            return true;
        }

        HandInteraction<MapRoomScreen> context = new(__instance, guiHand);
        LockRequest<HandInteraction<MapRoomScreen>> lockRequest = new(id, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, context);
        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);

        return false;
    }

    private static void ReceivedSimulationLockResponse(NitroxId id, bool lockAcquired, HandInteraction<MapRoomScreen> context)
    {
        if (lockAcquired)
        {
            skipPrefix = true;
            context.Target.OnHandClick(context.GuiHand);
            skipPrefix = false;
        }
        else
        {
            context.Target.gameObject.AddComponent<DenyOwnershipHand>();
        }
    }
}

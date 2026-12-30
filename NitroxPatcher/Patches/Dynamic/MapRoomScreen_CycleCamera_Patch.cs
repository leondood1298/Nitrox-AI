using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The player keeps controlling the current camera until the server grants the next one.
/// </summary>
public sealed partial class MapRoomScreen_CycleCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomScreen t) => t.CycleCamera(default));

    private static bool skipPrefix;

    public static bool Prefix(MapRoomScreen __instance, int direction)
    {
        if (skipPrefix)
        {
            return true;
        }

        MapRoomCamera nextCamera = PeekCamera(__instance, direction);
        if (!nextCamera || nextCamera == __instance.currentCamera || !nextCamera.TryGetIdOrWarn(out NitroxId id))
        {
            return true;
        }

        MapRoomCameraCycle context = new(__instance, direction);
        LockRequest<MapRoomCameraCycle> lockRequest = new(id, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, context);
        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);

        return false;
    }

    private static void ReceivedSimulationLockResponse(NitroxId id, bool lockAcquired, MapRoomCameraCycle context)
    {
        if (!lockAcquired)
        {
            return;
        }

        // While waiting for the answer, the player may have left the cameras, or the next camera may have become another one
        if (!context.Screen.currentCamera || !PeekCamera(context.Screen, context.Direction).TryGetNitroxId(out NitroxId nextId) || nextId != id)
        {
            Resolve<SimulationOwnership>().RequestSimulationLock(id, SimulationLockType.TRANSIENT);
            return;
        }

        skipPrefix = true;
        context.Screen.CycleCamera(context.Direction);
        skipPrefix = false;
    }

    /// <summary>
    /// Finds the camera that <see cref="MapRoomScreen.CycleCamera"/> would switch to, without switching to it.
    /// </summary>
    private static MapRoomCamera PeekCamera(MapRoomScreen screen, int direction)
    {
        int currentIndex = screen.currentIndex;
        screen.currentIndex = screen.NormalizeIndex(currentIndex + direction);
        MapRoomCamera camera = screen.FindCamera(direction);
        screen.currentIndex = currentIndex;
        return camera;
    }
}

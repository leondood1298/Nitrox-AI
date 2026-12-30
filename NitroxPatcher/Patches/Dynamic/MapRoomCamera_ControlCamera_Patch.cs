using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts the position of the camera the local player controls. A docked one only moves once it leaves its dock (see <see cref="MapRoomCameraDocking_UndockCamera_Patch"/>).
/// </summary>
public sealed partial class MapRoomCamera_ControlCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.ControlCamera(default));

    public static void Postfix(MapRoomCamera __instance)
    {
        if (!__instance.dockingPoint && __instance.TryGetIdOrWarn(out NitroxId id))
        {
            EntityPositionBroadcaster.Instance.WatchEntity(id);
        }
    }
}

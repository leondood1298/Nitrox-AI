using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The click is held back until the server grants the camera's exclusive lock, as for piloting a vehicle.
/// </summary>
public sealed partial class MapRoomScreen_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomScreen t) => t.OnHandClick(default(GUIHand)));

    public static bool Prefix(MapRoomScreen __instance, GUIHand guiHand) =>
        Resolve<MapRoomCameras>().TryStartControl(__instance, MapRoomCameras.CLICK_DIRECTION, () => __instance.OnHandClick(guiHand));
}

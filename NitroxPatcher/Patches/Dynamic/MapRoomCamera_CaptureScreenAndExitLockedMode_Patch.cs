using System.Collections;
using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class MapRoomCamera_CaptureScreenAndExitLockedMode_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.CaptureScreenAndExitLockedMode());

    public static IEnumerator Postfix(IEnumerator __result, MapRoomCamera __instance) => Resolve<MapRoomCameraPreviews>().BroadcastAfterCapture(__result, __instance);
}

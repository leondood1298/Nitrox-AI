using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Synchronizes the light of the camera the local player controls.
/// </summary>
public sealed partial class MapRoomCamera_HandleInput_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.HandleInput());

    public static void Prefix(MapRoomCamera __instance, out bool __state) => __state = __instance.lightsParent.activeSelf;

    public static void Postfix(MapRoomCamera __instance, bool __state)
    {
        if (__instance.lightsParent.activeSelf != __state && __instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Entities>().EntityMetadataChanged(__instance, id);
        }
    }
}

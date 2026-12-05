using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// Re-registering a known resource only moves it silently; we report the move to the scanner rooms
public sealed partial class ResourceTrackerDatabase_Register_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => ResourceTrackerDatabase.Register(string.Empty, Vector3.zero, TechType.None));

    public static void Prefix(string uniqueId, TechType resourceTechType, out Vector3? __state) => __state = MapRoomScans.FindRegisteredPosition(uniqueId, resourceTechType);

    public static void Postfix(string uniqueId, Vector3 resourcePosition, TechType resourceTechType, Vector3? __state) =>
        Resolve<MapRoomScans>().ResourceRegistered(uniqueId, resourceTechType, resourcePosition, __state);
}

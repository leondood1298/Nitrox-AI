using System.Collections.Generic;
using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Tells the other players about a resource the local player is the first to come across, so that everyone's scanner rooms find the same.
/// </summary>
public sealed partial class ResourceTracker_Register_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ResourceTracker t) => t.Register());

    public static void Prefix(ResourceTracker __instance, out bool __state) => __state = IsRegistered(__instance);

    public static void Postfix(ResourceTracker __instance, bool __state)
    {
        // An object without an id only exists for the local player
        if (!__state && IsRegistered(__instance) && __instance.TryGetNitroxId(out NitroxId id))
        {
            Resolve<IPacketSender>().Send(new ResourceDiscovered(new(id, __instance.techType.ToDto(), __instance.transform.position.ToDto())));
        }
    }

    internal static bool IsRegistered(ResourceTracker resourceTracker)
    {
        return ResourceTrackerDatabase.resources.TryGetValue(resourceTracker.techType, out Dictionary<string, ResourceTrackerDatabase.ResourceInfo> resources) &&
               resources.ContainsKey(resourceTracker.uniqueId);
    }
}

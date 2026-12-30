using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Tells the other players about a resource which is gone, e.g. because the local player picked it up.
/// </summary>
public sealed partial class ResourceTracker_Unregister_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ResourceTracker t) => t.Unregister());

    public static void Prefix(ResourceTracker __instance)
    {
        if (ResourceTracker_Register_Patch.IsRegistered(__instance) && __instance.TryGetNitroxId(out NitroxId id))
        {
            Resolve<IPacketSender>().Send(new ResourceRemoved(id, __instance.techType.ToDto()));
        }
    }
}

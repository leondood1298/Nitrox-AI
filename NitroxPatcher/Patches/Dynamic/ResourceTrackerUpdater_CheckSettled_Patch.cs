using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Tells the other players where a moving resource (e.g. a Reefback) is now. The game checks every 10 seconds if it still moves.
/// </summary>
public sealed partial class ResourceTrackerUpdater_CheckSettled_Patch : NitroxPatch, IDynamicPatch
{
    private const float MINIMUM_DISTANCE = 1f;

    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ResourceTrackerUpdater t) => t.CheckSettled());

    public static void Prefix(ResourceTrackerUpdater __instance)
    {
        ResourceTracker tracker = __instance.tracker;
        if ((__instance.transform.position - __instance.lastPosition).magnitude > MINIMUM_DISTANCE &&
            ResourceTracker_Register_Patch.IsRegistered(tracker) &&
            tracker.TryGetNitroxId(out NitroxId id) && Resolve<SimulationOwnership>().HasAnyLockType(id))
        {
            Resolve<IPacketSender>().Send(new ResourceDiscovered(new(id, tracker.techType.ToDto(), tracker.transform.position.ToDto())));
        }
    }
}

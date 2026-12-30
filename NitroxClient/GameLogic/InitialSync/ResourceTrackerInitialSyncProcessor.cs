using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic.InitialSync.Abstract;

namespace NitroxClient.GameLogic.InitialSync;

public sealed class ResourceTrackerInitialSyncProcessor : InitialSyncProcessor
{
    public ResourceTrackerInitialSyncProcessor()
    {
        AddStep(RestoreResources);
    }

    private static void RestoreResources(InitialPlayerSync packet)
    {
        Log.Info($"Received initial sync packet with {packet.TrackedResources.Count} tracked resources");
        foreach (TrackedResource resource in packet.TrackedResources)
        {
            ResourceTrackerDatabase.Register(resource.Id.ToString(), resource.Position.ToUnity(), resource.TechType.ToUnity());
        }
    }
}

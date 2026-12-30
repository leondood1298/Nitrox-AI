using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Holds the resources any player has come across so far, like the ResourceTrackerDatabase the game saves with the world.
/// </summary>
internal sealed class ResourceTrackerManager
{
    private readonly Lock resourcesLock = new();
    private readonly Dictionary<NitroxId, TrackedResource> resourcesById = [];

    public List<TrackedResource> GetResources()
    {
        lock (resourcesLock)
        {
            return [.. resourcesById.Values];
        }
    }

    public bool TryAdd(TrackedResource resource)
    {
        lock (resourcesLock)
        {
            return resourcesById.TryAdd(resource.Id, resource);
        }
    }

    public bool Remove(NitroxId id)
    {
        lock (resourcesLock)
        {
            return resourcesById.Remove(id);
        }
    }
}

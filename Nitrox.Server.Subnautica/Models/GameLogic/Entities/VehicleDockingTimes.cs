using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// A vehicle drawn into its bay still has its pilot aboard for a moment after its docking was accepted
internal sealed class VehicleDockingTimes(TimeProvider? timeProvider = null)
{
    private readonly Dictionary<NitroxId, DateTimeOffset> dockedAt = [];
    private readonly Lock dockedAtLock = new();
    private readonly TimeProvider timeProvider = timeProvider ?? TimeProvider.System;

    public void Docked(NitroxId vehicleId)
    {
        lock (dockedAtLock)
        {
            dockedAt[vehicleId] = timeProvider.GetUtcNow();
        }
    }

    public void Left(NitroxId vehicleId)
    {
        lock (dockedAtLock)
        {
            dockedAt.Remove(vehicleId);
        }
    }

    /// <returns>Null if the vehicle was loaded docked or left since.</returns>
    public TimeSpan? SinceDocked(NitroxId vehicleId)
    {
        lock (dockedAtLock)
        {
            return dockedAt.TryGetValue(vehicleId, out DateTimeOffset time) ? timeProvider.GetUtcNow() - time : null;
        }
    }
}

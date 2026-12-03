using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     When the server last let each vehicle dock. A docked vehicle is neither piloted nor driven, but one being drawn
///     into its bay still has its pilot aboard for a moment after its docking was accepted; piloting that comes later shows
///     that the vehicle left the bay without the server hearing of it. See <see cref="VehicleDockingAuthority.HasLeftBay" />.
/// </summary>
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

    /// <returns>
    ///     The time since the vehicle's last accepted docking, or null if it docked before the server started (it was loaded
    ///     docked) or left since.
    /// </returns>
    public TimeSpan? SinceDocked(NitroxId vehicleId)
    {
        lock (dockedAtLock)
        {
            return dockedAt.TryGetValue(vehicleId, out DateTimeOffset time) ? timeProvider.GetUtcNow() - time : null;
        }
    }
}

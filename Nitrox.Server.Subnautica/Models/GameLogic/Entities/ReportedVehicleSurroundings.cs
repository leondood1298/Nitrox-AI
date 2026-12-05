using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Whether a client last reported the world around each Seamoth and Prawn Suit settled (built, so it can simulate the vehicle).
/// </summary>
internal sealed class ReportedVehicleSurroundings
{
    private readonly Dictionary<NitroxId, bool> settledById = [];

    public void Set(NitroxId vehicleId, bool settled)
    {
        lock (settledById)
        {
            settledById[vehicleId] = settled;
        }
    }

    /// <returns>Null when the client has not reported the vehicle in this session.</returns>
    public bool? Get(NitroxId vehicleId)
    {
        lock (settledById)
        {
            return settledById.TryGetValue(vehicleId, out bool settled) ? settled : null;
        }
    }

    public void Remove(NitroxId vehicleId)
    {
        lock (settledById)
        {
            settledById.Remove(vehicleId);
        }
    }

    public void Clear()
    {
        lock (settledById)
        {
            settledById.Clear();
        }
    }
}

internal enum ReportedSurroundingsState
{
    NOT_A_REPORTING_VEHICLE,
    NOT_REPORTED,
    SETTLED,
    UNSETTLED
}

using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     What one player's game last reported, in this session, about the world around each Seamoth and Prawn Suit:
///     settled (built, so that game can simulate the vehicle) or not (see
///     <see cref="Nitrox.Model.Subnautica.Packets.VehicleSurroundingsReport" />).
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

    /// <returns>Null when the game has not reported the vehicle in this session.</returns>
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

/// <summary>
///     What the server holds of one player's report on one entity, for the diagnostics.
/// </summary>
internal enum ReportedSurroundingsState
{
    /// <summary>Not a Seamoth or Prawn Suit: the distance rule decides.</summary>
    NOT_A_REPORTING_VEHICLE,
    NOT_REPORTED,
    SETTLED,
    UNSETTLED
}

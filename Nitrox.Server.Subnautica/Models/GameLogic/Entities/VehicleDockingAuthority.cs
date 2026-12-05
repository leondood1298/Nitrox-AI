using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     A docking bay holds one vehicle; of two docking at once, the server keeps the first and sends the second out again.
///     A vehicle plainly elsewhere (driven, or docked in another bay) is taken out of its bay in case an undocking was missed.
/// </summary>
internal static class VehicleDockingAuthority
{
    // Longer than the game draws a vehicle into a bay plus the movement still on its way
    public static readonly TimeSpan DOCKING_DRAW_IN_TIME = TimeSpan.FromSeconds(5);

    public enum Decision
    {
        ACCEPT,
        IGNORE,
        SEND_OUT
    }

    public static Decision MayDock(Entity vehicle, Entity bay, bool senderSimulatesVehicle)
    {
        if (!senderSimulatesVehicle)
        {
            return Decision.IGNORE;
        }
        return bay.ChildEntities.Any(child => child is VehicleEntity && !child.Id.Equals(vehicle.Id)) ? Decision.SEND_OUT : Decision.ACCEPT;
    }

    public static bool MayUndock(Entity vehicle, Entity? bay, bool senderSimulatesVehicle)
    {
        return senderSimulatesVehicle && bay != null && bay.Id.Equals(vehicle.ParentId);
    }

    // A client sends driven movement only for a vehicle it does not keep docked
    public static bool HasLeftBay(Entity vehicle, bool driven, TimeSpan? sinceDocked)
    {
        if (vehicle is not VehicleEntity || vehicle.ParentId == null)
        {
            return false;
        }
        return driven && (sinceDocked == null || sinceDocked >= DOCKING_DRAW_IN_TIME);
    }
}

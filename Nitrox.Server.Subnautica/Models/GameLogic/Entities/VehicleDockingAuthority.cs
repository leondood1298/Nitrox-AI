using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Decides whether a vehicle may dock into or leave a docking bay (a moonpool's or a Cyclops'). A bay holds one
///     vehicle. Two vehicles entering one bay at the same moment both dock in their own games, as each game sees the bay
///     free until it hears of the other; the server keeps the first and sends the second one out again.
/// </summary>
/// <remarks>
///     A docked vehicle is a child of its bay on the server. Each game announces an undocking at the moment it commits to
///     it, and again when it ends. Should the server still miss one, the bay would stay taken for good (every later docking
///     refused) and the vehicle would be put back in the bay whenever its area loads, so the server also takes a vehicle out
///     of its bay when it is plainly elsewhere: driven (a game sends driven movement only for a vehicle it does not hold
///     docked) or docked in another bay (a docking reparents it). Being piloted proves nothing: a player can sit in a
///     vehicle the games keep docked.
/// </remarks>
internal static class VehicleDockingAuthority
{
    /// <summary>
    ///     Longer than the game draws a vehicle into a bay (about a second) plus the movement that is still on its way then.
    /// </summary>
    public static readonly TimeSpan DOCKING_DRAW_IN_TIME = TimeSpan.FromSeconds(5);

    public enum Decision
    {
        ACCEPT,

        /// <summary>The sender does not simulate the vehicle: nothing changes and nobody is told.</summary>
        IGNORE,

        /// <summary>The bay already holds another vehicle: the sender's game must undock it again.</summary>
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

    /// <summary>
    ///     A vehicle leaves a bay only when it is docked there and the player taking it out simulates it (it asked for the
    ///     vehicle's lock before undocking).
    /// </summary>
    public static bool MayUndock(Entity vehicle, Entity? bay, bool senderSimulatesVehicle)
    {
        return senderSimulatesVehicle && bay != null && bay.Id.Equals(vehicle.ParentId);
    }

    /// <returns>
    ///     True if a vehicle the server holds docked has left its bay after all: a player drives it (its game sends driven
    ///     movement for it, which a game does not for a vehicle it holds docked) later than its docking's draw-in, during
    ///     which movement sent before the docking may still arrive.
    /// </returns>
    /// <param name="sinceDocked">The time since the server accepted its docking; null if it was loaded docked.</param>
    public static bool HasLeftBay(Entity vehicle, bool driven, TimeSpan? sinceDocked)
    {
        if (vehicle is not VehicleEntity || vehicle.ParentId == null)
        {
            return false;
        }
        return driven && (sinceDocked == null || sinceDocked >= DOCKING_DRAW_IN_TIME);
    }
}

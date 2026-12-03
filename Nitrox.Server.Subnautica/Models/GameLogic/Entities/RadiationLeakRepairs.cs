using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     The health of a radiation leak of the Aurora, which several players can weld at the same moment. Each game sends
///     what its weld added (see <see cref="Nitrox.Model.Subnautica.Packets.RadiationLeakRepair" />); here the welds add
///     up, as two welders on one leak in one game would. A game that sent its leak's whole health instead made the
///     players' welds overwrite each other.
/// </summary>
internal static class RadiationLeakRepairs
{
    /// <param name="stored">The leak's stored state.</param>
    /// <param name="realTimeNow">The server's real time (TimeService.ActiveTime), which the games' radiation radius reads.</param>
    /// <returns>The leak's new state, or null when the weld adds nothing (the leak is whole already, or nothing was welded).</returns>
    public static RadiationMetadata? AddRepair(RadiationMetadata stored, float amount, float maxHealth, double realTimeNow)
    {
        if (amount <= 0f || maxHealth <= 0f || stored.Health >= maxHealth)
        {
            return null;
        }
        float health = Math.Min(stored.Health + amount, maxHealth);
        return new RadiationMetadata(health, health >= maxHealth ? (float)realTimeNow : -1f);
    }
}

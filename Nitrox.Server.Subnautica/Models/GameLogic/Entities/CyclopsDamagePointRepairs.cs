using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     The health of a breach in a Cyclops' hull, which several players can weld at the same moment: their welds add up,
///     as two welders on one breach in one game would.
/// </summary>
internal static class CyclopsDamagePointRepairs
{
    /// <returns>The breach's new state, or null when the weld adds nothing (the breach is whole already, or nothing was welded).</returns>
    public static CyclopsDamagePointMetadata? AddRepair(CyclopsDamagePointMetadata stored, float amount, float maxHealth)
    {
        if (amount <= 0f || maxHealth <= 0f || stored.Health >= maxHealth)
        {
            return null;
        }
        return new CyclopsDamagePointMetadata(Math.Min(stored.Health + amount, maxHealth));
    }
}

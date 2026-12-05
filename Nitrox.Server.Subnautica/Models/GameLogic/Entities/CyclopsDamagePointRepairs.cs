using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// Welds of several players on one Cyclops breach add up, as two welders in single player would
internal static class CyclopsDamagePointRepairs
{
    public static CyclopsDamagePointMetadata? AddRepair(CyclopsDamagePointMetadata stored, float amount, float maxHealth)
    {
        if (amount <= 0f || maxHealth <= 0f || stored.Health >= maxHealth)
        {
            return null;
        }
        return new CyclopsDamagePointMetadata(Math.Min(stored.Health + amount, maxHealth));
    }
}

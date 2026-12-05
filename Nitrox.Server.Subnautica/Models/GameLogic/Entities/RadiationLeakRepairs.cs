using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// Each client sends what its weld on an Aurora radiation leak added, so several welders add up
internal static class RadiationLeakRepairs
{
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

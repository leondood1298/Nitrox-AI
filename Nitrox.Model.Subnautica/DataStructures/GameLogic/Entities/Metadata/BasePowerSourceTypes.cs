namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// Bounds the server checks reported power source states against, as it has no game to ask.
public static class BasePowerSourceTypes
{
    // Assumed PowerSource.maxPower of each building; prefab data the IL does not show, so not confirmed.
    private const float SOLAR_MAX_POWER = 75f;
    private const float THERMAL_MAX_POWER = 250f;
    private const float BIOREACTOR_MAX_POWER = 500f;
    public const float NUCLEAR_MAX_POWER = 2500f;

    // Not a Lifepod cell's capacity (unknown), only a bound far above any plausible one
    private const float ESCAPE_POD_POWER_BOUND = 1000f;

    // _toConsume stays below the richest item: the largest entry of BaseBioReactor.charge
    public const float BIOREACTOR_MAX_FUEL_PROGRESS = 840f;

    // The only entry of BaseNuclearReactor.charge
    public const float NUCLEAR_MAX_FUEL_PROGRESS = 20000f;

    public static bool TryGetMaxPower(BasePowerSourceType sourceType, out float maxPower)
    {
        maxPower = sourceType switch
        {
            BasePowerSourceType.ESCAPE_POD => ESCAPE_POD_POWER_BOUND,
            _ => TryGetCapacity(sourceType, out float capacity) ? capacity : 0f
        };
        return maxPower > 0f;
    }

    public static bool TryGetCapacity(BasePowerSourceType sourceType, out float capacity)
    {
        capacity = sourceType switch
        {
            BasePowerSourceType.SOLAR => SOLAR_MAX_POWER,
            BasePowerSourceType.THERMAL => THERMAL_MAX_POWER,
            BasePowerSourceType.BIOREACTOR => BIOREACTOR_MAX_POWER,
            BasePowerSourceType.NUCLEAR => NUCLEAR_MAX_POWER,
            _ => 0f
        };
        return capacity > 0f;
    }

    public static bool TryGetMaxFuelProgress(BasePowerSourceType sourceType, out float maxFuelProgress)
    {
        maxFuelProgress = sourceType switch
        {
            BasePowerSourceType.BIOREACTOR => BIOREACTOR_MAX_FUEL_PROGRESS,
            BasePowerSourceType.NUCLEAR => NUCLEAR_MAX_FUEL_PROGRESS,
            _ => 0f
        };
        return maxFuelProgress > 0f;
    }
}

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

public enum BasePowerSourceType
{
    UNKNOWN,
    SOLAR,
    THERMAL,
    BIOREACTOR,
    NUCLEAR,
    // A Lifepod power cell (a PowerSource with a RegeneratePowerSource)
    ESCAPE_POD
}

namespace NitroxClient.GameLogic;

/// <summary>
///     The game destroys a flare itself only in Flare.Update, once a lit flare's energy is down to 0. Every other
///     destruction of its object (cell unloading, quitting, a respawn) leaves the flare in the world.
/// </summary>
public static class FlareBurnout
{
    public static bool ReportsDestroyed(float energyLeft, bool simulatedHere) => simulatedHere && energyLeft <= 0f;
}

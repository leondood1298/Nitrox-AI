namespace NitroxClient.GameLogic;

/// <summary>
///     When a destroyed flare is gone from the world for everyone.
/// </summary>
/// <remarks>
///     The game destroys a flare itself in one place only: Flare.Update calls Destroy(gameObject, 2) once a lit flare's
///     energy is down to 0. Every other destruction of its object leaves the flare where it is: its cell unloading when the
///     player who simulates it moves away, the world being torn down when the game quits, the object being replaced by a
///     respawn. Reporting those as burnt out deleted dropped flares, lit or not, for every player.
/// </remarks>
public static class FlareBurnout
{
    /// <param name="energyLeft">The flare's <c>Flare.energyLeft</c> when its object is destroyed.</param>
    /// <param name="simulatedHere">This game holds a lock on the flare, so it speaks for it.</param>
    public static bool ReportsDestroyed(float energyLeft, bool simulatedHere) => simulatedHere && energyLeft <= 0f;
}

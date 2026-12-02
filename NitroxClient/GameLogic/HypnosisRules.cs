using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     What a Mesmer's simulating game tells when the Mesmer's target changes (<see cref="CreatureEffects" />).
/// </summary>
public static class HypnosisRules
{
    /// <param name="hypnotizedBefore">The other player the Mesmer held, or null.</param>
    /// <param name="targetNow">The other player it takes now, or null (nobody, or this game's own player).</param>
    /// <returns>Whether the player held before is told it is over, and whether the new one is told it starts.</returns>
    public static (bool End, bool Start) Messages(NitroxId? hypnotizedBefore, NitroxId? targetNow)
    {
        if (Equals(hypnotizedBefore, targetNow))
        {
            return (false, false);
        }
        return (hypnotizedBefore != null, targetNow != null);
    }
}

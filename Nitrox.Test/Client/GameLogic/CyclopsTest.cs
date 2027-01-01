using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     What a game that does not simulate a Cyclops shows of a hit its simulating player's game took.
/// </summary>
[TestClass]
public sealed class CyclopsTest
{
    [TestMethod]
    [DataRow(false, false, true, Cyclops.HitReplay.HULL_AND_CREW)]
    [DataRow(false, false, false, Cyclops.HitReplay.HULL)]
    [DataRow(true, false, true, Cyclops.HitReplay.NONE)]
    [DataRow(false, true, true, Cyclops.HitReplay.NONE)]
    public void OnlyAPassengerGetsTheCrewWarningsToo(bool simulatedHere, bool destroyedOrExploding, bool localPlayerAboard, Cyclops.HitReplay expected)
    {
        Cyclops.GetHitReplay(simulatedHere, destroyedOrExploding, localPlayerAboard).Should().Be(expected);
    }
}

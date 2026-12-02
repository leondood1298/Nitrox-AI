using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     What a game that does not simulate a Cyclops shows of a hit its simulating player's game took.
/// </summary>
[TestClass]
public sealed class CyclopsTest
{
    [TestMethod]
    public void PassengerGetsTheHullReactionAndTheCrewWarnings()
    {
        Cyclops.GetHitReplay(simulatedHere: false, destroyedOrExploding: false, localPlayerAboard: true).Should().Be(Cyclops.HitReplay.HULL_AND_CREW);
    }

    [TestMethod]
    public void PlayerOutsideGetsTheHullReactionOnlyAndNoInteriorWarnings()
    {
        Cyclops.GetHitReplay(simulatedHere: false, destroyedOrExploding: false, localPlayerAboard: false).Should().Be(Cyclops.HitReplay.HULL);
    }

    [TestMethod]
    public void SimulatingPlayerDoesNotReplayTheHitItTookItself()
    {
        Cyclops.GetHitReplay(simulatedHere: true, destroyedOrExploding: false, localPlayerAboard: true).Should().Be(Cyclops.HitReplay.NONE);
    }

    [TestMethod]
    public void WreckOrExplodingCyclopsReplaysNoHit()
    {
        Cyclops.GetHitReplay(simulatedHere: false, destroyedOrExploding: true, localPlayerAboard: true).Should().Be(Cyclops.HitReplay.NONE);
    }
}

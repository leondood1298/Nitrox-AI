using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     What a game that does not simulate a Cyclops shows of a hit its simulating player's game took.
/// </summary>
[TestClass]
public sealed class CyclopsTest
{
    [TestMethod]
    public void AVoiceManagerThatWaitsForNoNextVoiceIsStuck()
    {
        Cyclops.IsVoiceManagerStuck(ready: false, nextVoicePlanned: false).Should().BeTrue("TryPlayNext found the player not aboard and planned nothing");
        Cyclops.IsVoiceManagerStuck(ready: false, nextVoicePlanned: true).Should().BeFalse("the next queued voice is still to come");
        Cyclops.IsVoiceManagerStuck(ready: true, nextVoicePlanned: false).Should().BeFalse();
    }

    [TestMethod]
    public void EachDamagePointKeepsOneLeakEffectAndAllEffectsAreUsed()
    {
        Cyclops.GetDamagePointEffectIndex(0, 3).Should().Be(0);
        Cyclops.GetDamagePointEffectIndex(4, 3).Should().Be(1);
        Cyclops.GetDamagePointEffectIndex(8, 3).Should().Be(2);
    }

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

    [TestMethod]
    public void OnlyTheSimulatingGamesOwnRunOfAHitShocksTheAttacker()
    {
        // Its shock then reaches the game that simulates the attacker, which alone changes the attacker's health
        Cyclops.IsShieldShockDealtOnlyHere(simulatedHere: true, replayingHit: false).Should().BeTrue();
        Cyclops.IsShieldShockDealtOnlyHere(simulatedHere: false, replayingHit: true).Should().BeFalse();
        Cyclops.IsShieldShockDealtOnlyHere(simulatedHere: true, replayingHit: true).Should().BeFalse();
    }
}

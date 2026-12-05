using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.Helpers;
using NSubstitute;
using static NitroxClient.GameLogic.CreatureHealthManager;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     A hit is applied once, by the client that simulates its target, whichever client dealt it.
/// </summary>
[TestClass]
public sealed class CreatureHealthManagerTest
{
    [TestMethod]
    public void BiteOfACreatureThisGameSimulatesOnAVehicleAnotherGameSimulatesIsSentToThatGame()
    {
        HitSource bite = GetCreatureAttackSource(creatureSimulatedHere: true, creatureSimulatedElsewhere: false);

        Route(bite, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: false).Should().Be(HitOutcome.Forward);
    }

    [TestMethod]
    public void BiteOfACreatureThisGameSimulatesOnAVehicleThisGameSimulatesIsApplied()
    {
        HitSource bite = GetCreatureAttackSource(creatureSimulatedHere: true, creatureSimulatedElsewhere: false);

        Route(bite, targetSimulatedHere: true, targetSimulatedElsewhere: false, changesWithoutSimulator: false).Should().Be(HitOutcome.Apply);
    }

    [TestMethod]
    public void HitOfACopyOfAnotherGamesCreatureIsLeftToThatGame()
    {
        // That client deals the same attack on its side and sends it here: applying the copy's hit as well would count it twice
        HitSource copyAttack = GetCreatureAttackSource(creatureSimulatedHere: false, creatureSimulatedElsewhere: true);

        copyAttack.Should().Be(HitSource.RemoteCopy);
        Route(copyAttack, targetSimulatedHere: true, targetSimulatedElsewhere: false, changesWithoutSimulator: false).Should().Be(HitOutcome.Ignore);
        Route(copyAttack, targetSimulatedHere: true, targetSimulatedElsewhere: false, changesWithoutSimulator: true).Should().Be(HitOutcome.Ignore);
        Route(copyAttack, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: true).Should().Be(HitOutcome.Ignore);
    }

    [TestMethod]
    public void CreatureNobodySimulatesAttacksInEveryGameAndOnlyTheTargetsSimulatorCountsIt()
    {
        HitSource attack = GetCreatureAttackSource(creatureSimulatedHere: false, creatureSimulatedElsewhere: false);

        attack.Should().Be(HitSource.World);
        Route(attack, targetSimulatedHere: true, targetSimulatedElsewhere: false, changesWithoutSimulator: false).Should().Be(HitOutcome.Apply);
        Route(attack, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: false).Should().Be(HitOutcome.Ignore);
    }

    [TestMethod]
    public void DamageEveryGameDealsOnItsOwnCopyOfAVehicleCountsOnlyWhereTheVehicleIsSimulated()
    {
        // Crush depth, lava, fire in a Cyclops, a torpedo's explosion
        Route(HitSource.World, targetSimulatedHere: true, targetSimulatedElsewhere: false, changesWithoutSimulator: false).Should().Be(HitOutcome.Apply);
        Route(HitSource.World, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: false).Should().Be(HitOutcome.Ignore);
        Route(HitSource.World, targetSimulatedHere: false, targetSimulatedElsewhere: false, changesWithoutSimulator: false)
            .Should().Be(HitOutcome.Ignore, "a vehicle's health only changes where it is simulated, which shares it");
    }

    [TestMethod]
    public void CreatureNobodySimulatesKeepsTheDamageItTakesInEachGame()
    {
        Route(HitSource.World, targetSimulatedHere: false, targetSimulatedElsewhere: false, changesWithoutSimulator: true).Should().Be(HitOutcome.Apply);
    }

    [TestMethod]
    public void DamageEveryGameDealsOnACreatureAnotherGameSimulatesCountsOnlyThere()
    {
        Route(HitSource.World, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: true).Should().Be(HitOutcome.Ignore);
    }

    [TestMethod]
    public void LocalPlayersAttackOnSomethingAnotherGameSimulatesIsSentToThatGame()
    {
        // Knife, Prawn Suit claw and drill, the local player's vehicle ramming another player's vehicle
        Route(HitSource.Local, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: false).Should().Be(HitOutcome.Forward);
        Route(HitSource.Local, targetSimulatedHere: false, targetSimulatedElsewhere: true, changesWithoutSimulator: true).Should().Be(HitOutcome.Forward);
        Route(HitSource.Local, targetSimulatedHere: false, targetSimulatedElsewhere: false, changesWithoutSimulator: true)
            .Should().Be(HitOutcome.Forward, "the server sends it back when nobody simulates the creature");
    }

    [TestMethod]
    public void OnlyTheGameThatSimulatedACreatureWhenItDiedDecidesWhatFollowsItsDeath()
    {
        // A creature's attack tells the death of its target after the hit, when the death has already released the lock
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        SimulationOwnership simulationOwnership = new(Substitute.For<IMultiplayerSession>(), packetSender);
        CreatureHealthManager manager = new(packetSender, new ThrottledPacketSender(packetSender), simulationOwnership);
        NitroxId simulated = new();
        NitroxId killedHere = new();

        simulationOwnership.SimulateEntity(simulated, SimulationLockType.TRANSIENT);
        manager.OnKilledWhileSimulated(killedHere);

        manager.DecidesDeath(simulated).Should().BeTrue();
        manager.DecidesDeath(killedHere).Should().BeTrue();
        manager.DecidesDeath(new NitroxId()).Should().BeFalse("another player simulates it, or nobody does and every client would spawn a respawner");
    }
}

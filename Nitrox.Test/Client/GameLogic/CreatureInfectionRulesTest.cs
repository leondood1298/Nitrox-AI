using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class CreatureInfectionRulesTest
{
    /// <summary>
    ///     Creature.ProcessInfection infects a creature when its roll is below this.
    /// </summary>
    private const float GAME_INFECTION_CHANCE = 0.05f;

    [TestMethod]
    public void TheRollsOfACreatureAreTheSameInEveryGameAndVersion()
    {
        // Another value would make creatures of existing worlds change their infection after an update
        NitroxId id = new("0f8a3c52-9d1e-4b7a-8e33-5c2b1a7d9e04");

        CreatureInfectionRules.Roll(id).Should().Be(0.48199439f);
        CreatureInfectionRules.BornHeroRoll(id).Should().Be(0.886610806f);
    }

    [TestMethod]
    public void AboutOneCreatureInTwentyIsInfected()
    {
        const int COUNT = 20000;
        int infected = 0;
        NitroxId id = new("6b1f0e2a-0000-4000-8000-000000000000");
        for (int i = 0; i < COUNT; i++)
        {
            float roll = CreatureInfectionRules.Roll(id);
            roll.Should().BeGreaterThanOrEqualTo(0f).And.BeLessThan(1f);
            if (roll < GAME_INFECTION_CHANCE)
            {
                infected++;
            }
            // Consecutive ids, as the server's generator hands out
            id = id.Increment();
        }

        ((float)infected / COUNT).Should().BeApproximately(GAME_INFECTION_CHANCE, 0.005f);
    }

    [TestMethod]
    public void AboutOnePeeperInTwentyIsBornAHeroIndependentlyOfItsInfection()
    {
        const int COUNT = 20000;
        int heroes = 0;
        int infectedHeroes = 0;
        NitroxId id = new("6b1f0e2a-0000-4000-8000-000000000000");
        for (int i = 0; i < COUNT; i++)
        {
            float heroRoll = CreatureInfectionRules.BornHeroRoll(id);
            heroRoll.Should().BeGreaterThanOrEqualTo(0f).And.BeLessThan(1f);
            if (heroRoll < CreatureInfectionRules.BORN_HERO_CHANCE)
            {
                heroes++;
                if (CreatureInfectionRules.Roll(id) < GAME_INFECTION_CHANCE)
                {
                    infectedHeroes++;
                }
            }
            id = id.Increment();
        }

        ((float)heroes / COUNT).Should().BeApproximately(CreatureInfectionRules.BORN_HERO_CHANCE, 0.005f);
        // The same roll for both would make every infected peeper a hero, and BecomeHero cures it
        ((float)infectedHeroes / heroes).Should().BeLessThan(0.15f);
    }

    [TestMethod]
    [DataRow(CreatureMetadata.NO_ENZYME, 1000f, true)]
    [DataRow(1060f, 1000f, false)]
    [DataRow(1060f, 1100f, false)]
    [DataRow(1060f, 1180f, true)]
    [DataRow(CreatureMetadata.LASTING_ENZYME, 1000f, false)]
    public void ABornHeroRechargesOnlyLongAfterItsEnzymeRanOut(float enzymeEndTime, float now, bool expected)
    {
        CreatureInfectionRules.MayBornHeroRecharge(enzymeEndTime, now, 120f).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(60f, false, 1060f)]
    [DataRow(0f, false, CreatureMetadata.NO_ENZYME)]
    [DataRow(60f, true, CreatureMetadata.LASTING_ENZYME)]
    public void EnzymeRunsOutAfterWhatIsLeftExceptInThePrisonAquarium(float enzymeAmount, bool inPrisonAquarium, float expected)
    {
        CreatureInfectionRules.GetEnzymeEndTime(1000f, enzymeAmount, inPrisonAquarium).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(1060f, 1000f, 60f)]
    [DataRow(1060f, 1030f, 30f)]
    [DataRow(1060f, 1100f, 0f)]
    [DataRow(5000f, 1000f, 60f)]
    [DataRow(CreatureMetadata.LASTING_ENZYME, 1000f, 60f)]
    public void PlayerWhoGetsAHeroPeeperGivesItTheEnzymeThatIsLeft(float enzymeEndTime, float now, float expectedLeft)
    {
        CreatureInfectionRules.GetEnzymeLeft(enzymeEndTime, now, 60f).Should().Be(expectedLeft);
    }
}

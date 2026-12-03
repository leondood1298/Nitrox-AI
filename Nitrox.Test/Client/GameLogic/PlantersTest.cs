using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class PlantersTest
{
    [TestMethod]
    public void SeedOfAnotherPlayerWaitsWhileThisGamesOwnSeedHoldsTheSlot()
    {
        Planters.CanTakeSlot(false, false).Should().BeTrue();
        Planters.CanTakeSlot(true, true).Should().BeTrue();
        Planters.CanTakeSlot(true, false).Should().BeFalse();
    }

    [TestMethod]
    public void SeedThatLostItsSlotGoesWhereTheServerSaysWhenThatSlotIsFreeHere()
    {
        Planters.MoveOf(10, true).Should().Be(Planters.SeedMove.TO_SERVER_SLOT);
        Planters.MoveOf(10, false).Should().Be(Planters.SeedMove.TO_FREE_SLOT_REPORTED, "this game holds another plant there the server has not heard of");
        Planters.MoveOf(PlanterSlotTaken.ANY_FREE_SLOT, false).Should().Be(Planters.SeedMove.TO_FREE_SLOT_REPORTED);
        Planters.MoveOf(PlanterSlotTaken.PLANTER_FULL, false).Should().Be(Planters.SeedMove.GIVE_BACK);
    }

    [TestMethod]
    public void PlantWithFruitOrHealthOnTheServerHasGrown()
    {
        Planters.HasGrown(new PlantableMetadata(100f, 0)).Should().BeFalse();
        Planters.HasGrown(new PlantableMetadata(100f, 0, null, 160f)).Should().BeTrue();
        Planters.HasGrown(new PlantableMetadata(100f, 0, new FruitPlantMetadata(new bool[20], 200f), PlantableMetadata.NO_HEALTH)).Should().BeTrue();
    }

    [TestMethod]
    public void TreeGrownUnderFastGrowIsStillGrownAfterTheCheatIsOff()
    {
        // The first join of the second live test: planted at 13111.25 and grown with fast grow, joined at 13894 without it
        PlantableMetadata metadata = new(13111.25f, 3, new FruitPlantMetadata(new bool[20], 14023.261f), 160f);
        const float GROWTH_DURATION = 1200f;

        float timeStartGrowth = Planters.TimeStartGrowth(metadata, 13894f, GROWTH_DURATION);

        (13894f - timeStartGrowth).Should().BeGreaterThan(GROWTH_DURATION);
    }

    [TestMethod]
    public void GrownPlantKeepsItsGrowthStartWhenItHasGrownByTime()
    {
        PlantableMetadata metadata = new(100f, 3, null, 160f);

        Planters.TimeStartGrowth(metadata, 5000f, 1200f).Should().Be(100f);
    }

    [TestMethod]
    public void PlantNotKnownAsGrownKeepsItsGrowthStart()
    {
        Planters.TimeStartGrowth(new PlantableMetadata(13111.25f, 3), 13894f, 1200f).Should().Be(13111.25f);
        Planters.TimeStartGrowth(new PlantableMetadata(-1f, 3), 13894f, 1200f).Should().Be(-1f);
    }

    [TestMethod]
    public void GrownPlantWithoutGrowthStartIsGrownNow()
    {
        PlantableMetadata metadata = new(-1f, 3, null, 160f);

        (13894f - Planters.TimeStartGrowth(metadata, 13894f, 1200f)).Should().BeGreaterThan(1200f);
    }
}

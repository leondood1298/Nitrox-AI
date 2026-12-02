using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class PlanterSlotsTest
{
    [TestMethod]
    public void SlotHeldByAnotherSeedIsTakenAndTheLaterSeedGetsTheNextFreeSlot()
    {
        WorldEntity bed = Planter("FarmingTray");
        Seed(bed, 10);

        PlanterSlots.IsTaken(bed, NewSeed(bed, 10), out int slotToTake).Should().BeTrue();
        slotToTake.Should().Be(6, "the first small slot of the bed is free");
        PlanterSlots.IsTaken(bed, NewSeed(bed, 12), out _).Should().BeFalse();
    }

    [TestMethod]
    public void SmallSeedUnderALargePlantIsTakenAndMovesOutFromUnderIt()
    {
        // Campaign ffarm1: Blood Oil in big slot 0 of an exterior bed, an Acid Mushroom spore in small id 6 at the same moment
        WorldEntity bed = Planter("FarmingTray");
        Seed(bed, 0);

        PlanterSlots.IsTaken(bed, NewSeed(bed, 6), out int slotToTake).Should().BeTrue();
        slotToTake.Should().Be(10);
    }

    [TestMethod]
    public void LargeSeedOverASmallPlantIsTakenAndMovesToTheNextBigSlot()
    {
        WorldEntity bed = Planter("FarmingTray");
        Seed(bed, 6);

        PlanterSlots.IsTaken(bed, NewSeed(bed, 0), out int slotToTake).Should().BeTrue();
        slotToTake.Should().Be(1);
    }

    [TestMethod]
    public void SeedWithoutAFreeSlotOfItsSizeFindsThePlanterFull()
    {
        WorldEntity pot = Planter("PlanterPot");
        Seed(pot, 1);

        PlanterSlots.IsTaken(pot, NewSeed(pot, 0), out int slotToTake).Should().BeTrue();
        slotToTake.Should().Be(PlanterSlotTaken.PLANTER_FULL);
    }

    [TestMethod]
    public void PlanterOfUnknownLayoutComparesSlotsAndLetsTheGameChoose()
    {
        WorldEntity locker = Planter("SmallLocker");
        Seed(locker, 0);

        PlanterSlots.IsTaken(locker, NewSeed(locker, 0), out int slotToTake).Should().BeTrue();
        slotToTake.Should().Be(PlanterSlotTaken.ANY_FREE_SLOT);
        PlanterSlots.IsTaken(locker, NewSeed(locker, 1), out _).Should().BeFalse();
    }

    [TestMethod]
    public void SeedPlantedAgainInItsOwnSlotDoesNotTakeItFromItself()
    {
        WorldEntity bed = Planter("FarmingTray");
        InventoryItemEntity seed = Seed(bed, 2);

        PlanterSlots.IsTaken(bed, new InventoryItemEntity(seed.Id, seed.ClassId, seed.TechType, new PlantableMetadata(9f, 2), bed.Id, [], false), out _).Should().BeFalse();
    }

    [TestMethod]
    public void AnythingButAPlantedSeedIsLeftAlone()
    {
        WorldEntity bed = Planter("FarmingTray");
        Seed(bed, 0);
        InventoryItemEntity storedItem = new(new NitroxId(), "item", new NitroxTechType("Titanium"), null, bed.Id, [], false);

        PlanterSlots.IsTaken(bed, storedItem, out _).Should().BeFalse();
    }

    [TestMethod]
    public void SavedPlantsOverEachOtherAreGivenTheirOwnGround()
    {
        // What campaign ffarm1 saved: Blood Kelp in SlotID 0 and an Acid Mushroom in SlotID 6 of one exterior bed
        WorldEntity bed = Planter("FarmingTray");
        InventoryItemEntity kelp = Seed(bed, 0);
        InventoryItemEntity mushroom = Seed(bed, 6);
        InventoryItemEntity apart = Seed(bed, 20);

        PlanterRepair repair = PlanterSlots.RepairAfterLoad([bed, kelp, mushroom, apart]);

        SlotOf(kelp).Should().Be(0);
        SlotOf(mushroom).Should().Be(10);
        SlotOf(apart).Should().Be(20);
        repair.Moved.Should().ContainSingle().Which.Should().Be(new PlanterRepair.Move(mushroom, 6, 10));
        repair.Removed.Should().BeEmpty();
    }

    [TestMethod]
    public void SavedPlantOverAnotherInAFullPlanterIsRemoved()
    {
        WorldEntity pot = Planter("PlanterPot");
        Seed(pot, 0);
        InventoryItemEntity small = Seed(pot, 1);

        PlanterRepair repair = PlanterSlots.RepairAfterLoad([pot]);

        repair.Removed.Should().ContainSingle().Which.Plant.Should().BeSameAs(small);
    }

    private static int SlotOf(Entity plant) => ((PlantableMetadata)plant.Metadata).SlotID;

    private static WorldEntity Planter(string techType) => new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType(techType), 0, "planter", false, new NitroxId(), null);

    private static InventoryItemEntity NewSeed(Entity planter, int slot) => new(new NitroxId(), "seed", new NitroxTechType("MelonSeed"), new PlantableMetadata(5f, slot), planter.Id, [], false);

    private static InventoryItemEntity Seed(Entity planter, int slot)
    {
        InventoryItemEntity seed = NewSeed(planter, slot);
        planter.ChildEntities.Add(seed);
        return seed;
    }
}

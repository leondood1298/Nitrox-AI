using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class PlanterLayoutTest
{
    [TestMethod]
    public void EveryPlanterKindHasTheSlotsOfItsPrefab()
    {
        Layout(new PlanterEntity(new NitroxId(), new NitroxId())).Should().Be(new PlanterLayout(4, 16));
        Layout(Built("PlanterBox")).Should().Be(new PlanterLayout(4, 16));
        Layout(Built("PlanterPot")).Should().Be(new PlanterLayout(1, 4));
        Layout(Built("PlanterPot2")).Should().Be(new PlanterLayout(1, 4));
        Layout(Built("PlanterPot3")).Should().Be(new PlanterLayout(1, 4));
        Layout(Built("PlanterShelf")).Should().Be(new PlanterLayout(0, 1));
        Layout(Built("FarmingTray")).Should().Be(new PlanterLayout(6, 24));
        PlanterLayout.TryGet(Built("SmallLocker"), out _).Should().BeFalse();
    }

    [TestMethod]
    public void BigSlotStandsOverItsFourSmallSlots()
    {
        // The exterior grow bed of campaign ffarm1: big slot 0 is over small ids 6 to 9
        PlanterLayout bed = new(6, 24);

        bed.Overlap(0, 6).Should().BeTrue();
        bed.Overlap(9, 0).Should().BeTrue();
        bed.Overlap(0, 10).Should().BeFalse();
        bed.Overlap(1, 10).Should().BeTrue();
        bed.Overlap(5, 29).Should().BeTrue();
        bed.Overlap(0, 1).Should().BeFalse();
        bed.Overlap(6, 7).Should().BeFalse();
        bed.Overlap(7, 7).Should().BeTrue();
    }

    [TestMethod]
    public void FreeSlotIsTheFirstTheGameWouldGive()
    {
        PlanterLayout bed = new(6, 24);

        bed.FreeSlot([0], false).Should().Be(10, "small ids 6 to 9 are under the large plant");
        bed.FreeSlot([6], true).Should().Be(1, "a small plant takes big slot 0");
        bed.FreeSlot([], true).Should().Be(0);
        bed.FreeSlot([0, 1, 2, 3, 4, 5], false).Should().Be(PlanterLayout.NO_SLOT);
        new PlanterLayout(0, 1).FreeSlot([], true).Should().Be(PlanterLayout.NO_SLOT, "the shelf takes no large plant");
        new PlanterLayout(0, 1).FreeSlot([], false).Should().Be(0);
    }

    private static PlanterLayout Layout(Entity planter)
    {
        PlanterLayout.TryGet(planter, out PlanterLayout? layout).Should().BeTrue();
        return layout!;
    }

    private static WorldEntity Built(string techType) => new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType(techType), 0, "planter", false, new NitroxId(), null);
}

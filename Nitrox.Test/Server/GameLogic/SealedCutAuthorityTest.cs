using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Test.Server.GameLogic;

[TestClass]
public sealed class SealedCutAuthorityTest
{
    private const float MAX = 450f;

    [TestMethod]
    public void CutsOfTwoPlayersAddUp()
    {
        EntityMetadata first = SealedCutAuthority.AddCut(null, new StarshipDoorMetadata(true, false, true, 25f), 25f, MAX, out _)!;

        EntityMetadata second = SealedCutAuthority.AddCut(first, new StarshipDoorMetadata(true, false, true, 25f), 25f, MAX, out bool opened)!;

        second.Should().BeEquivalentTo(new StarshipDoorMetadata(true, false, true, 50f));
        opened.Should().BeFalse();
    }

    [TestMethod]
    public void TheCutThatReachesTheTotalOpensIt()
    {
        SupplyCrateMetadata stored = new(false, true, 440f);

        EntityMetadata cut = SealedCutAuthority.AddCut(stored, null, 25f, MAX, out bool opened)!;

        opened.Should().BeTrue();
        cut.Should().BeEquivalentTo(new SupplyCrateMetadata(false, false, MAX));
    }

    [TestMethod]
    public void AnOpenThingIsNotCutAgain()
    {
        SealedCutAuthority.AddCut(new SealedDoorMetadata(false, MAX), new SealedDoorMetadata(true, 100f), 25f, MAX, out bool opened).Should().BeNull();

        opened.Should().BeFalse();
    }

    [TestMethod]
    public void AThingWithoutCutStateIsNotCut()
    {
        SealedCutAuthority.AddCut(new BeaconMetadata("Alpha"), null, 25f, MAX, out _).Should().BeNull();
    }

    [TestMethod]
    public void AnUpdateFromAGameThatIsBehindKeepsTheCutAndTheOpening()
    {
        StarshipDoorMetadata stored = new(true, false, false, MAX);

        EntityMetadata merged = SealedCutAuthority.Merge(stored, new StarshipDoorMetadata(false, false, true, 120f));

        merged.Should().BeEquivalentTo(new StarshipDoorMetadata(false, false, false, MAX));
    }

    [TestMethod]
    public void AnUpdateFurtherAlongIsTakenAsSent()
    {
        StarshipDoorMetadata requested = new(true, false, true, 200f);

        SealedCutAuthority.Merge(new StarshipDoorMetadata(true, false, true, 100f), requested).Should().BeSameAs(requested);
    }
}

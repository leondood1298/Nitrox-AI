using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class PlayerMetadataAuthorityTest
{
    [TestMethod]
    public void TheBodysListIsMadeFromThePlayersEquippedItems()
    {
        // An old save held the lungs' oxygen on the body while the player wore a tank
        NitroxId tank = new();
        NitroxId fins = new();
        Dictionary<NitroxId, NitroxTechType> world = new() { [tank] = new NitroxTechType("Tank"), [fins] = new NitroxTechType("Fins") };

        PlayerMetadata equipment = PlayerMetadataAuthority.FromEquippedItems([new("Tank", tank), new("Foots", fins)], id => world.GetValueOrDefault(id), out List<string> unknownSlots);

        equipment.EquippedItems.Select(item => (item.Slot, item.Id, item.TechType.Name)).Should().BeEquivalentTo([("Tank", tank, "Tank"), ("Foots", fins, "Fins")]);
        unknownSlots.Should().BeEmpty();
    }

    [TestMethod]
    public void AnEquippedItemTheServerDoesNotKnowIsLeftOutAndNamed()
    {
        NitroxId tank = new();

        PlayerMetadata equipment = PlayerMetadataAuthority.FromEquippedItems([new("Tank", tank), new("Body", new NitroxId())], id => id == tank ? new NitroxTechType("Tank") : null, out List<string> unknownSlots);

        equipment.EquippedItems.Should().ContainSingle().Which.Slot.Should().Be("Tank");
        unknownSlots.Should().Equal("Body");
    }
}

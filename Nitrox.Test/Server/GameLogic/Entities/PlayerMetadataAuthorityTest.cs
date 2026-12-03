using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class PlayerMetadataAuthorityTest
{
    [TestMethod]
    public void EquipmentAPlayerChangesInARunningGameIsAccepted()
    {
        PlayerMetadataAuthority.Judge(true, true, true, true).Should().Be(PlayerMetadataVerdict.ACCEPT);
    }

    [TestMethod]
    public void EquipmentSentWhileThePlayerIsStillJoiningIsRefused()
    {
        // Rejoin 1 of the live test: the game emptied the list while it put the joining player's tank on
        PlayerMetadataAuthority.Judge(true, true, true, false).Should().Be(PlayerMetadataVerdict.NOT_JOINED_YET);
    }

    [TestMethod]
    public void EquipmentForAnotherPlayersBodyIsRefused()
    {
        PlayerMetadataAuthority.Judge(true, true, false, true).Should().Be(PlayerMetadataVerdict.OTHER_PLAYERS_BODY);
    }

    [TestMethod]
    public void OtherMetadataCannotTakeThePlaceOfABodysEquipmentList()
    {
        // The lungs' oxygen of a damage report used to be stored on the body
        PlayerMetadataAuthority.Judge(true, false, true, true).Should().Be(PlayerMetadataVerdict.NOT_EQUIPMENT);
        PlayerMetadataAuthority.Judge(true, false, false, true).Should().Be(PlayerMetadataVerdict.NOT_EQUIPMENT);
    }

    [TestMethod]
    public void EquipmentListForSomethingThatIsNoPlayerIsRefused()
    {
        PlayerMetadataAuthority.Judge(false, true, false, true).Should().Be(PlayerMetadataVerdict.NOT_ON_A_PLAYER);
    }

    [TestMethod]
    public void OtherMetadataForOtherEntitiesIsLeftToTheOtherRules()
    {
        PlayerMetadataAuthority.Judge(false, false, false, false).Should().Be(PlayerMetadataVerdict.NOT_PLAYER_STATE);
    }

    [TestMethod]
    public void TheBodysListIsMadeFromThePlayersEquippedItems()
    {
        // Trial fplay1: an old save held the lungs' oxygen on the body while the player wore a tank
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

    [TestMethod]
    public void NothingEquippedGivesAnEmptyList()
    {
        PlayerMetadata equipment = PlayerMetadataAuthority.FromEquippedItems([], _ => null, out List<string> unknownSlots);

        equipment.EquippedItems.Should().BeEmpty();
        unknownSlots.Should().BeEmpty();
    }
}

using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.GameLogic;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A supply crate is a placeholder group whose item is a child entity of the crate. The item has to leave the crate
///     on the server when it is taken, or the next player to load the crate, and everyone after a restart, would find
///     it there again.
/// </summary>
[TestClass]
public sealed class PickupItemPacketProcessorTest
{
    private const string BATTERY_CRATE_CLASS_ID = "580154dd-b2a3-4da1-be14-9a22e20385c8";
    private const string BATTERY_CLASS_ID = "d4bfebc0-a5e6-47d3-b4a7-d5e47f614ed6";

    [TestMethod]
    public async Task AnItemTakenFromACrateIsNoLongerInTheCrate()
    {
        ConnectedPlayers players = new();
        Player taker = players.Connect("Taker");
        players.Connect("Other");
        EntityRegistry entityRegistry = new(NullLogger<EntityRegistry>.Instance);
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        SimulationOwnershipData ownership = new();
        WorldEntityManager worldEntityManager = new(packetSender, entityRegistry, null!, players.PlayerManager, null!, NullLogger<WorldEntityManager>.Instance);
        ScannerRoomManager scannerRoomManager = ScannerRoomScenarioFixture.CreateManager(entityRegistry, ownership, new ScannerRoomDiagnostics(NullLogger<ScannerRoomDiagnostics>.Instance),
            packetSender, players.PlayerManager, worldEntityManager);
        PickupItemPacketProcessor processor = new(entityRegistry, worldEntityManager, ownership, scannerRoomManager, new ItemClaims(entityRegistry, players.PlayerManager));

        PlaceholderGroupWorldEntity crate = new(new NitroxTransform(new NitroxVector3(10, -20, 30), NitroxQuaternion.Identity, NitroxVector3.One), 0, BATTERY_CRATE_CLASS_ID, true,
            new NitroxId(), new NitroxTechType("None"), new SupplyCrateMetadata(true, false, 0), null, [], 0);
        PrefabPlaceholderEntity item = new(new NitroxTransform(new NitroxVector3(0, 0.3f, 0), NitroxQuaternion.Identity, NitroxVector3.One), 0, BATTERY_CLASS_ID, true,
            new NitroxId(), new NitroxTechType("Battery"), null, crate.Id, [], 0);
        crate.ChildEntities.Add(item);
        entityRegistry.AddOrUpdate(crate);
        entityRegistry.AddOrUpdate(item);

        InventoryItemEntity taken = new(item.Id, BATTERY_CLASS_ID, new NitroxTechType("Battery"), null, taker.GameObjectId, []);
        await processor.Process(new AuthProcessorContext(taker, packetSender), new PickupItem(taken));

        crate.ChildEntities.Should().BeEmpty();
        crate.Metadata.Should().BeOfType<SupplyCrateMetadata>().Which.Open.Should().BeTrue();
        entityRegistry.GetEntityById(item.Id).Value.Should().BeSameAs(taken);
    }

    [TestMethod]
    public async Task TheFirstOfTwoPlayersToPickUpAnItemGetsIt()
    {
        ItemClaimScenario scenario = new();
        PickupItemPacketProcessor processor = CreateProcessor(scenario);
        WorldEntity item = scenario.AddWorldItem();

        await processor.Process(scenario.Context(scenario.PlayerA), new PickupItem(ItemClaimScenario.InInventoryOf(item.Id, scenario.PlayerA)));
        await processor.Process(scenario.Context(scenario.PlayerB), new PickupItem(ItemClaimScenario.InInventoryOf(item.Id, scenario.PlayerB)));

        scenario.EntityRegistry.GetEntityById(item.Id).Value.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        // Bob's game is told where the item is and who got it; nobody hears of Bob's pickup
        scenario.SentTo<SpawnEntities>(scenario.PlayerB).Single().Entities.Single().ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        ItemClaimLost lost = scenario.SentTo<ItemClaimLost>(scenario.PlayerB).Single();
        lost.WinnerName.Should().Be("Alice");
        lost.RemoveLocalCopy.Should().BeFalse();
        scenario.SentToOthersOf<SpawnEntities>(scenario.PlayerB).Should().BeEmpty();
        scenario.SentToOthersOf<SpawnEntities>(scenario.PlayerA).Should().ContainSingle();
    }

    [TestMethod]
    public async Task AnItemMadeFromASourceAnotherPlayerGotFirstIsRemoved()
    {
        ItemClaimScenario scenario = new();
        PickupItemPacketProcessor processor = CreateProcessor(scenario);
        ItemSource cabinet = new(new NitroxId(), "medkit");
        InventoryItemEntity alicesMedkit = new(new NitroxId(), "medkit", new NitroxTechType("FirstAidKit"), null, scenario.PlayerA.GameObjectId, []);
        InventoryItemEntity bobsMedkit = new(new NitroxId(), "medkit", new NitroxTechType("FirstAidKit"), null, scenario.PlayerB.GameObjectId, []);

        await processor.Process(scenario.Context(scenario.PlayerA), new PickupItem(alicesMedkit, cabinet));
        await processor.Process(scenario.Context(scenario.PlayerB), new PickupItem(bobsMedkit, cabinet));

        scenario.EntityRegistry.GetEntityById(alicesMedkit.Id).HasValue.Should().BeTrue();
        scenario.EntityRegistry.GetEntityById(bobsMedkit.Id).HasValue.Should().BeFalse();
        ItemClaimLost lost = scenario.SentTo<ItemClaimLost>(scenario.PlayerB).Single();
        lost.ItemId.Should().Be(bobsMedkit.Id);
        lost.RemoveLocalCopy.Should().BeTrue();
        lost.WinnerName.Should().Be("Alice");
    }

    [TestMethod]
    public async Task TwoPlayersPickingOneMelonPlantAtTheSameMomentGetOneMelon()
    {
        // Campaign ffarm1: each game made its own Melon from one plant; the games name the planted seed as the source
        ItemClaimScenario scenario = new();
        PickupItemPacketProcessor processor = CreateProcessor(scenario);
        ItemSource melonPlant = new(new NitroxId(), "pick");
        InventoryItemEntity alicesMelon = new(new NitroxId(), "melon", new NitroxTechType("Melon"), null, scenario.PlayerA.GameObjectId, []);
        InventoryItemEntity bobsMelon = new(new NitroxId(), "melon", new NitroxTechType("Melon"), null, scenario.PlayerB.GameObjectId, []);

        await processor.Process(scenario.Context(scenario.PlayerA), new PickupItem(alicesMelon, melonPlant));
        await processor.Process(scenario.Context(scenario.PlayerB), new PickupItem(bobsMelon, melonPlant));

        scenario.EntityRegistry.GetEntityById(alicesMelon.Id).HasValue.Should().BeTrue();
        scenario.EntityRegistry.GetEntityById(bobsMelon.Id).HasValue.Should().BeFalse();
        scenario.SentTo<ItemClaimLost>(scenario.PlayerB).Single().RemoveLocalCopy.Should().BeTrue();
    }

    [TestMethod]
    public async Task ANewPlayersStartingItemsReachTheOthersWithThePlayerNotBefore()
    {
        ItemClaimScenario scenario = new();
        PickupItemPacketProcessor processor = CreateProcessor(scenario);
        scenario.PlayerB.HasFinishedInitialSync = false;
        InventoryItemEntity startingItem = new(new NitroxId(), "water", new NitroxTechType("FilteredWater"), null, scenario.PlayerB.GameObjectId, []);

        await processor.Process(scenario.Context(scenario.PlayerB), new PickupItem(startingItem));

        // Alice's game does not know Bob's body yet: it gets the item with Bob's announcement, which carries the body
        scenario.SentToOthersOf<SpawnEntities>(scenario.PlayerB).Should().BeEmpty();
        scenario.EntityRegistry.GetEntityById(scenario.PlayerB.GameObjectId).Value.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(startingItem);
    }

    [TestMethod]
    public void OthersAreToldOfAnItemUnlessItWentIntoTheInventoryOfAPlayerTheyDoNotKnowYet()
    {
        NitroxId body = new();
        InventoryItemEntity inOwnInventory = new(new NitroxId(), "water", new NitroxTechType("FilteredWater"), null, body, []);
        InventoryItemEntity inALocker = new(new NitroxId(), "water", new NitroxTechType("FilteredWater"), null, new NitroxId(), []);

        PickupItemPacketProcessor.OthersAreTold(inOwnInventory, body, senderHasFinishedLoading: false).Should().BeFalse();
        PickupItemPacketProcessor.OthersAreTold(inOwnInventory, body, senderHasFinishedLoading: true).Should().BeTrue();
        PickupItemPacketProcessor.OthersAreTold(inALocker, body, senderHasFinishedLoading: false).Should().BeTrue();
    }

    private static PickupItemPacketProcessor CreateProcessor(ItemClaimScenario scenario) =>
        new(scenario.EntityRegistry, scenario.WorldEntityManager, scenario.Ownership, scenario.ScannerRoomManager, scenario.ItemClaims);
}

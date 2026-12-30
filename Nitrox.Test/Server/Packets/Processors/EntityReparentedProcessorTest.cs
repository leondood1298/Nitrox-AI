using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class EntityReparentedProcessorTest
{
    [TestMethod]
    public async Task OfTwoPlayersTakingTheSameItemOutOfALockerTheFirstGetsIt()
    {
        ItemClaimScenario scenario = new();
        EntityReparentedProcessor processor = new(scenario.EntityRegistry, scenario.WorldEntityManager, scenario.ItemClaims, NullLogger<EntityReparentedProcessor>.Instance);
        InventoryItemEntity item = scenario.AddItemIn(scenario.Locker.Id);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityReparented(item.Id, scenario.PlayerA.GameObjectId));
        await processor.Process(scenario.Context(scenario.PlayerB), new EntityReparented(item.Id, scenario.PlayerB.GameObjectId));

        item.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        // Bob's game moves the item to where it is: into Alice's hands
        EntityReparented correction = scenario.SentTo<EntityReparented>(scenario.PlayerB).Single();
        correction.Id.Should().Be(item.Id);
        correction.NewParentId.Should().Be(scenario.PlayerA.GameObjectId);
        scenario.SentTo<ItemClaimLost>(scenario.PlayerB).Single().WinnerName.Should().Be("Alice");
        scenario.SentToOthersOf<EntityReparented>(scenario.PlayerB).Should().BeEmpty();
    }

    [TestMethod]
    public async Task APlayerMovesTheirOwnItemIntoALocker()
    {
        ItemClaimScenario scenario = new();
        EntityReparentedProcessor processor = new(scenario.EntityRegistry, scenario.WorldEntityManager, scenario.ItemClaims, NullLogger<EntityReparentedProcessor>.Instance);
        InventoryItemEntity item = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityReparented(item.Id, scenario.Locker.Id));

        item.ParentId.Should().Be(scenario.Locker.Id);
        scenario.SentToOthersOf<EntityReparented>(scenario.PlayerA).Should().ContainSingle();
    }

    [TestMethod]
    public async Task ACameraThatLeavesItsDockIsAnEntityOfTheWorld()
    {
        ItemClaimScenario scenario = new();
        EntityReparentedProcessor processor = new(scenario.EntityRegistry, scenario.WorldEntityManager, scenario.ItemClaims, NullLogger<EntityReparentedProcessor>.Instance);
        Entity dock = MapRoomEntity.CreateDefaultChildren(new NitroxId(), 0)[0];
        GlobalRootEntity camera = dock.ChildEntities.OfType<GlobalRootEntity>().Single();
        scenario.EntityRegistry.AddOrUpdate(dock);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityReparented(camera.Id, null));

        dock.ChildEntities.Should().BeEmpty();
        scenario.WorldEntityManager.GetGlobalRootEntities(true).Should().ContainSingle().Which.Should().BeSameAs(camera);
        scenario.SentToOthersOf<EntityReparented>(scenario.PlayerA).Should().ContainSingle().Which.NewParentId.Should().BeNull();
    }

    [TestMethod]
    public async Task ACameraAnotherPlayerPickedUpMeanwhileStaysInTheirInventory()
    {
        ItemClaimScenario scenario = new();
        EntityReparentedProcessor processor = new(scenario.EntityRegistry, scenario.WorldEntityManager, scenario.ItemClaims, NullLogger<EntityReparentedProcessor>.Instance);
        InventoryItemEntity camera = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        await processor.Process(scenario.Context(scenario.PlayerB), new EntityReparented(camera.Id, null));

        camera.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        scenario.SentTo<EntityReparented>(scenario.PlayerB).Should().ContainSingle().Which.NewParentId.Should().Be(scenario.PlayerA.GameObjectId);
    }
}

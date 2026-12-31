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
public class MapRoomCameraUndockedProcessorTest
{
    [TestMethod]
    public async Task ShouldMakeTheCameraAnEntityOfTheWorld()
    {
        ItemClaimScenario scenario = new();
        MapRoomCameraUndockedProcessor processor = new(scenario.EntityRegistry, scenario.WorldEntityManager, NullLogger<MapRoomCameraUndockedProcessor>.Instance);
        Entity dock = MapRoomEntity.CreateDefaultChildren(new NitroxId(), 0)[0];
        GlobalRootEntity camera = dock.ChildEntities.OfType<GlobalRootEntity>().Single();
        scenario.EntityRegistry.AddOrUpdate(dock);

        await processor.Process(scenario.Context(scenario.PlayerA), new MapRoomCameraUndocked(camera.Id));

        dock.ChildEntities.Should().BeEmpty();
        scenario.WorldEntityManager.GetGlobalRootEntities(true).Should().ContainSingle().Which.Should().BeSameAs(camera);
        scenario.SentToOthersOf<MapRoomCameraUndocked>(scenario.PlayerA).Should().ContainSingle();
    }

    [TestMethod]
    public async Task ShouldLeaveACameraInTheInventoryOfThePlayerWhoPickedItUp()
    {
        ItemClaimScenario scenario = new();
        MapRoomCameraUndockedProcessor processor = new(scenario.EntityRegistry, scenario.WorldEntityManager, NullLogger<MapRoomCameraUndockedProcessor>.Instance);
        InventoryItemEntity camera = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        await processor.Process(scenario.Context(scenario.PlayerB), new MapRoomCameraUndocked(camera.Id));

        camera.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        scenario.SentToOthersOf<MapRoomCameraUndocked>(scenario.PlayerB).Should().BeEmpty();
    }
}

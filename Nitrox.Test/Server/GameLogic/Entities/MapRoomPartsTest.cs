using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Test.Server.GameLogic.Entities;

[TestClass]
public class MapRoomPartsTest
{
    [TestMethod]
    public void ScannerRoomSavedWithoutDocksGetsItsPartsAndKeepsItsUpgrades()
    {
        MapRoomEntity room = new(new NitroxId(), new NitroxId(), new NitroxInt3(0, 0, 0));
        InventoryItemEntity upgrade = new(new NitroxId(), "chip", new NitroxTechType("MapRoomUpgradeScanRange"), null, room.Id, []);
        GlobalRootEntity oldDockedCamera = Camera(1, room.Id);
        PathBasedChildEntity oldFabricator = new("MapRoomFabricatorSpawn/MapRoomFabricator(Clone)", new NitroxId(), null, null, room.Id, []);
        room.ChildEntities.AddRange([upgrade, oldDockedCamera, oldFabricator]);
        GlobalRootEntity looseCamera = Camera(2, null);
        EntityRegistry registry = new(NullLogger<EntityRegistry>.Instance);
        registry.AddEntitiesIgnoringDuplicate([room, looseCamera]);

        MapRoomParts.RepairAfterLoad(registry);
        int entitiesAfterFirstLoad = registry.GetAllEntities().Count;
        // A world saved with the new parts is left as it is
        MapRoomParts.RepairAfterLoad(registry);

        room.ChildEntities.Should().Contain(upgrade).And.NotContain([oldDockedCamera, oldFabricator]);
        Entity dockedCamera = room.ChildEntities.OfType<PathBasedChildEntity>().SelectMany(part => part.ChildEntities).Should().ContainSingle("only one camera was docked").Which;
        registry.GetEntityById(dockedCamera.Id).HasValue.Should().BeTrue();
        dockedCamera.Metadata.Should().BeOfType<MapRoomCameraMetadata>().Which.CameraNumber.Should().Be(3);
        looseCamera.ChildEntities.Should().ContainSingle().Which.Should().BeOfType<InstalledBatteryEntity>();
        registry.GetEntityById(oldDockedCamera.Id).HasValue.Should().BeFalse();
        registry.GetAllEntities().Should().HaveCount(entitiesAfterFirstLoad);

        static GlobalRootEntity Camera(int number, NitroxId? parentId) => new(new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL,
            "camera", true, new NitroxId(), new NitroxTechType("MapRoomCamera"), new MapRoomCameraMetadata(number, false, 400), parentId, []);
    }
}

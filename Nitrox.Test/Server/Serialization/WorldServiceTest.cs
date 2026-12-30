using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Serialization;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Serialization;
using Nitrox.Server.Subnautica.Models.Serialization.World;

namespace Nitrox.Test.Server.Serialization;

[TestClass]
public sealed class WorldServiceTest
{
    private string folder = null!;

    [TestInitialize]
    public void Setup()
    {
        folder = Path.Combine(Path.GetTempPath(), $"nitrox-version-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(folder, true);

    [TestMethod]
    public void VersionFileOfThisBuildHasTheCurrentSaveFormat()
    {
        string path = Path.Combine(folder, "Version.json");
        new ServerJsonSerializer(NullLogger<ServerJsonSerializer>.Instance).Serialize(path, new SaveFileVersion());

        WorldService.TryReadSaveFormat(path).Should().Be(NitroxSaveFormat.CURRENT);
    }

    [TestMethod]
    public void VersionFileWithoutSaveFormatIsFromAnOlderBuild()
    {
        string path = Path.Combine(folder, "Version.json");
        File.WriteAllText(path, """{"Major":1,"Minor":9,"Build":0,"Revision":0}""");

        WorldService.TryReadSaveFormat(path).Should().Be(NitroxSaveFormat.UNKNOWN);
    }

    [TestMethod]
    public void UnreadableVersionFileHasNoFormat()
    {
        string path = Path.Combine(folder, "Version.json");
        File.WriteAllText(path, "{ cut");

        WorldService.TryReadSaveFormat(path).Should().BeNull();
    }

    [TestMethod]
    public void EntitiesSavedWithTransformsThatAreNotFiniteAreGivenFiniteOnes()
    {
        NitroxVector3 notANumber = new(float.NaN, float.NaN, float.NaN);
        GlobalRootEntity vehicle = new(new NitroxTransform(notANumber, NitroxQuaternion.Identity, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, "seamoth", true, new NitroxId(),
            new NitroxTechType("Seamoth"), null, null, []);
        GlobalRootEntity child = new(new NitroxTransform(new NitroxVector3(1, 2, 3), new NitroxQuaternion(float.NaN, 0, 0, 1), NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, "item", true,
            new NitroxId(), new NitroxTechType("Titanium"), null, vehicle.Id, []);
        vehicle.ChildEntities.Add(child);

        List<(WorldEntity Entity, string Place)> healed = WorldService.HealTransformsThatAreNotFinite([vehicle]);

        healed.Select(entry => entry.Entity).Should().Equal(vehicle, child);
        vehicle.Transform.LocalPosition.Should().Be(NitroxVector3.Zero);
        child.Transform.LocalPosition.Should().Be(new NitroxVector3(1, 2, 3), "only what is not a number is replaced");
        child.Transform.LocalRotation.Should().Be(NitroxQuaternion.Identity);
    }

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

        WorldService.EnsureMapRoomsHaveTheirParts(registry);
        int entitiesAfterFirstLoad = registry.GetAllEntities().Count;
        // A world saved with the new parts is left as it is
        WorldService.EnsureMapRoomsHaveTheirParts(registry);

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

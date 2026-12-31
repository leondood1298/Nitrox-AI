using FluentAssertions.Equivalency;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.Serialization;

namespace Nitrox.Test.Server.Serialization;

/// <summary>
///     What a world's save holds comes back as it was, the right metadata type inside its entity included.
/// </summary>
[TestClass]
public sealed class ServerJsonSerializerTest
{
    private readonly ServerJsonSerializer serializer = new(NullLogger<ServerJsonSerializer>.Instance);

    public static IEnumerable<object[]> SavedMetadata =>
    [
        [new PowerSourceMetadata(216.5f, 1234.5f, BasePowerSourceType.NUCLEAR, 61.25f)],
        [new ThermalPlantMetadata(48.5f)],
        // A laser-cut door or crate that somebody then opened: one metadata carries both
        [new StarshipDoorMetadata(false, true, false, 100f)],
        [new SupplyCrateMetadata(true, false, 100f)],
        [new TimeCapsuleMetadata(true, "instance-1", "content-1", "Hi", "From the surface", "a.jpg",
                                 [new TimeCapsuleMetadata.Item(new NitroxTechType("Flashlight"), true, new NitroxTechType("Battery"), 75f)])]
    ];

    [TestMethod]
    [DynamicData(nameof(SavedMetadata))]
    public void SaveKeepsTheMetadataOfAnEntity(EntityMetadata metadata)
    {
        ModuleEntity entity = ModuleEntity.MakeEmpty();
        entity.Id = new NitroxId();
        entity.Metadata = metadata;

        AssertSaved(entity);
    }

    [TestMethod]
    public void SaveKeepsTheLifepodsPowerCellsInsideThePod()
    {
        EscapePodEntity pod = new(NitroxVector3.Zero, new NitroxId(), new EscapePodMetadata(true, false));
        pod.ChildEntities.Add(new EscapePodPowerCellEntity(new NitroxId(), 2, pod.Id) { Metadata = new PowerSourceMetadata(14.5f, 0f, BasePowerSourceType.ESCAPE_POD) });

        AssertSaved(pod);
    }

    [TestMethod]
    public void SaveKeepsTheRocketsTimeCapsuleWithItsTextAndItems()
    {
        VehicleEntity rocket = new(null, 0f, new NitroxTransform(), "", false, new NitroxId(), new NitroxTechType("RocketBase"), null);
        PlayerTimeCapsuleEntity capsule = new(new NitroxId(), rocket.Id, new PlayerTimeCapsuleMetadata("Hello from 4546B", ""));
        capsule.ChildEntities.Add(new InventoryItemEntity(new NitroxId(), "titanium-class-id", new NitroxTechType("Titanium"), null, capsule.Id, []));
        rocket.ChildEntities.Add(capsule);

        AssertSaved(rocket);
    }

    [TestMethod]
    public void SaveKeepsAFiltrationMachinesTimersAndItsWater()
    {
        InteriorPieceEntity machine = InteriorPieceEntity.MakeEmpty();
        machine.Id = new NitroxId();
        machine.Metadata = new FiltrationMachineMetadata(512.5f, FiltrationMachineMetadata.IDLE);
        machine.ChildEntities.Add(new InventoryItemEntity(new NitroxId(), "water-class-id", new NitroxTechType("BigFilteredWater"), null, machine.Id, []));

        AssertSaved(machine);
    }

    private void AssertSaved<T>(T entity) where T : Entity
    {
        using MemoryStream output = new();
        serializer.Serialize(output, entity);
        using MemoryStream input = new(output.ToArray());

        // The cell is computed from the transform, which not every entity has
        serializer.Deserialize<T>(input).Should().BeEquivalentTo(entity, options => options.RespectingRuntimeTypes().Excluding((IMemberInfo member) => member.Name == nameof(WorldEntity.AbsoluteEntityCell)));
    }
}

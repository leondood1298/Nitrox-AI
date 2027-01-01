using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Serialization;
using Nitrox.Server.Subnautica.Models.Serialization.SaveDataUpgrades;

namespace Nitrox.Test.Server.Serialization;

[TestClass]
public sealed class UpgradeV1900Test
{
    private const string ENTITIES = "Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities";

    private string folder = null!;

    [TestInitialize]
    public void Setup() => folder = Directory.CreateTempSubdirectory("nitrox-upgrade-test-").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(folder, true);

    [TestMethod]
    [DataRow("InventoryItemEntity", "Flashlight", null, 0, "", "BatterySlot")]
    [DataRow("VehicleEntity", "Seamoth", null, 0, "", "BatterySlot")]
    [DataRow("VehicleEntity", "Exosuit", null, 0, "", "BatterySlot1")]
    [DataRow("VehicleEntity", "Exosuit", null, 1, "BatterySlot2", "BatterySlot2")]
    [DataRow("PathBasedChildEntity", null, "cyclopspower/generator/SubPowerSocket1/SubPowerCell1", 0, "", "PowerCellSlot")]
    public void ABatterySavedWithItsNumberIsFoundByItsSlot(string parentType, string? parentTechType, string? parentPath, int componentIndex, string energyMixinPath, string storageRootPath)
    {
        InstalledBatteryEntity battery = (InstalledBatteryEntity)Upgrade($$"""
            {
                "$type": "{{ENTITIES}}.{{parentType}}, Nitrox.Model.Subnautica", "Id": "ffd43901-24dd-4cbe-a481-e1434597c283",
                "TechType": {{Quote(parentTechType)}}, "Path": {{Quote(parentPath)}},
                "ChildEntities": [{
                    "$type": "{{ENTITIES}}.InstalledBatteryEntity, Nitrox.Model.Subnautica", "ComponentIndex": {{componentIndex}}, "Id": "5d0f6f71-f180-4da2-b9b8-808b190fd214", "TechType": "Battery",
                    "Metadata": { "$type": "{{ENTITIES}}.Metadata.BatteryMetadata, Nitrox.Model.Subnautica", "Charge": 42.0 },
                    "ParentId": "ffd43901-24dd-4cbe-a481-e1434597c283", "ChildEntities": []
                }]
            }
            """).ChildEntities.Single();

        battery.EnergyMixinPath.Should().Be(energyMixinPath);
        battery.StorageRootPath.Should().Be(storageRootPath);
        battery.Metadata.Should().BeOfType<BatteryMetadata>().Which.Charge.Should().Be(42f);
    }

    [TestMethod]
    public void AFlashlightKeepsItsLight()
    {
        Entity flashlight = Upgrade($$"""
            {
                "$type": "{{ENTITIES}}.InventoryItemEntity, Nitrox.Model.Subnautica", "Id": "ffd43901-24dd-4cbe-a481-e1434597c283", "TechType": "Flashlight",
                "Metadata": { "$type": "{{ENTITIES}}.Metadata.FlashlightMetadata, Nitrox.Model.Subnautica", "On": true }, "ChildEntities": []
            }
            """);

        flashlight.Metadata.Should().BeOfType<ToggleLightsMetadata>().Which.Active.Should().BeTrue();
    }

    [TestMethod]
    public void APowerCellOfTheEscapePodKeepsItsIdAndPower()
    {
        PrefabChildEntity cell = Upgrade($$"""
            {
                "$type": "{{ENTITIES}}.EscapePodPowerCellEntity, Nitrox.Model.Subnautica", "CellIndex": 2, "Id": "ffd43901-24dd-4cbe-a481-e1434597c283", "Level": 0, "TechType": "None", "ClassId": null,
                "Metadata": { "$type": "{{ENTITIES}}.Metadata.PowerSourceMetadata, Nitrox.Model.Subnautica", "Power": 14.5 }, "SpawnedByServer": true, "ChildEntities": []
            }
            """, "GlobalRootData.json").Should().BeOfType<PrefabChildEntity>().Subject;

        cell.Id.Should().Be(new NitroxId("ffd43901-24dd-4cbe-a481-e1434597c283"));
        cell.ComponentIndex.Should().Be(2);
        cell.Metadata.Should().BeOfType<PowerSourceMetadata>().Which.Power.Should().Be(14.5f);
    }

    private static string Quote(string? value) => value == null ? "null" : $"\"{value}\"";

    private Entity Upgrade(string entityJson, string fileName = "EntityData.json")
    {
        string path = Path.Combine(folder, fileName);
        File.WriteAllText(path, $$"""{"Entities": [{{entityJson}}]}""");
        new Upgrade_V1900(NullLogger<Upgrade_V1900>.Instance).UpgradeSaveFiles(folder, ".json");
        return new ServerJsonSerializer(NullLogger<ServerJsonSerializer>.Instance).Deserialize<EntityData>(path).Entities.Single();
    }
}

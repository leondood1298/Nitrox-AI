using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Nitrox.Server.Subnautica.Models.Serialization.SaveDataUpgrades;

public class Upgrade_V1900(ILogger<Upgrade_V1900> logger) : SaveDataUpgrade(logger)
{
    public override Version TargetVersion { get; } = new(1, 9, 0, 0);

    protected override void UpgradeEntityData(JObject data)
    {
        RefactorFlashlightMetadata(data);
        RefactorInstalledBatteries(data);
    }

    protected override void UpgradeGlobalRootData(JObject data)
    {
        RefactorFlashlightMetadata(data);
        RefactorInstalledBatteries(data);
    }

    private static void RefactorFlashlightMetadata(JObject data)
    {
        const string FLASHLIGHT_METADATA_TYPE = "Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata.FlashlightMetadata, Nitrox.Model.Subnautica";
        const string TOGGLE_LIGHTS_METADATA_TYPE = "Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata.ToggleLightsMetadata, Nitrox.Model.Subnautica";

        List<JProperty> flashlightTypeProperties = [.. data.DescendantsAndSelf().OfType<JProperty>().Where(p => p.Name == "$type" && (string)p.Value == FLASHLIGHT_METADATA_TYPE)];

        foreach (JProperty typeProperty in flashlightTypeProperties)
        {
            if (typeProperty.Parent is JObject parentObject)
            {
                typeProperty.Value = TOGGLE_LIGHTS_METADATA_TYPE;
                JProperty onProperty = parentObject.Property("On");
                parentObject.Add("Active", onProperty.Value);
                onProperty.Remove();
            }
        }
    }

    /// <summary>
    ///     An installed battery used to be saved with the number of its <c>EnergyMixin</c> under the parent, now with where the slot is.
    /// </summary>
    private static void RefactorInstalledBatteries(JObject data)
    {
        const string INSTALLED_BATTERY_TYPE = "Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.InstalledBatteryEntity, Nitrox.Model.Subnautica";

        List<JObject> installedBatteries = [.. data.DescendantsAndSelf().OfType<JObject>().Where(o => (string)o["$type"] == INSTALLED_BATTERY_TYPE && o.ContainsKey("ComponentIndex"))];

        foreach (JObject battery in installedBatteries)
        {
            JObject parent = battery.Ancestors().OfType<JObject>().FirstOrDefault();
            (string energyMixinPath, string storageRootPath) = ((string)parent?["TechType"], (int)battery["ComponentIndex"]) switch
            {
                ("Exosuit", 0) => ("", "BatterySlot1"),
                ("Exosuit", _) => ("BatterySlot2", "BatterySlot2"),
                // The Cyclops' cells are each in their own child
                _ when ((string)parent?["Path"])?.Contains("SubPowerCell") == true => ("", "PowerCellSlot"),
                _ => ("", "BatterySlot")
            };
            battery.Remove("ComponentIndex");
            battery.Add("EnergyMixinPath", energyMixinPath);
            battery.Add("StorageRootPath", storageRootPath);
        }
    }
}

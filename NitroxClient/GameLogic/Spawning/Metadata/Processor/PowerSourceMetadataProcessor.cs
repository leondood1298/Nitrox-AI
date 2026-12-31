using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class PowerSourceMetadataProcessor : EntityMetadataProcessor<PowerSourceMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, PowerSourceMetadata metadata)
    {
        if (gameObject.TryGetComponent(out PowerSource powerSource))
        {
            // Not PowerSource.SetPower, which only the simulating client may run (PowerSource_SetPower_Patch)
            powerSource.power = Mathf.Clamp(metadata.Power, 0f, powerSource.maxPower);
            BasePowerSources.SetFuelConsumed(powerSource, metadata.SourceType, metadata.FuelConsumed);
            // The game only ever raises the temperature, so a restored thermal plant would forget its peak
            if (metadata.Temperature > 0f && gameObject.TryGetComponent(out ThermalPlant thermalPlant))
            {
                thermalPlant.temperature = Mathf.Max(thermalPlant.temperature, metadata.Temperature);
            }
        }
        else
        {
            Log.Error($"Could not find PowerSource on {gameObject.name}");
        }
    }
}

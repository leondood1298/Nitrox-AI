using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class BaseFloodMetadataProcessor : EntityMetadataProcessor<BaseFloodMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, BaseFloodMetadata metadata)
    {
        BaseFloodSim baseFloodSim = gameObject.GetComponent<BaseFloodSim>();

        if (!baseFloodSim)
        {
            Log.Error($"Could not find BaseFloodSim on {gameObject.name}");
            return;
        }

        float[] incoming = metadata.FlatValueGrid;
        // A grid of another base shape would throw in BaseFloodSim's restore and break its Update loop for good
        if (incoming == null || incoming.Length != baseFloodSim.shape.Size)
        {
            return;
        }

        baseFloodSim.OnProtoSerialize(null);
        if (incoming.Sum() <= baseFloodSim.flatValueGrid.Sum())
        {
            // Already at least as flooded: a delayed snapshot must not set our flooding back, but a fresh joiner catches up
            return;
        }

        baseFloodSim.flatValueGrid = incoming;
        baseFloodSim.OnProtoDeserialize(null);
    }
}

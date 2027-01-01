using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class BaseReactorMetadataProcessor : EntityMetadataProcessor<BaseReactorMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, BaseReactorMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out PowerSource powerSource))
        {
            Log.Error($"[{nameof(BaseReactorMetadataProcessor)}] Could not find {nameof(PowerSource)} on {gameObject.name}");
            return;
        }

        powerSource.power = metadata.Power;
        if (gameObject.TryGetComponent(out BaseBioReactor bioReactor))
        {
            bioReactor._toConsume = metadata.ToConsume;
        }
        else if (gameObject.TryGetComponent(out BaseNuclearReactor nuclearReactor))
        {
            nuclearReactor._toConsume = metadata.ToConsume;
        }
    }
}

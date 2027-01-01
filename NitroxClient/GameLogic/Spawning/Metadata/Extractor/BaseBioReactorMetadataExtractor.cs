using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class BaseBioReactorMetadataExtractor : EntityMetadataExtractor<BaseBioReactor, BaseReactorMetadata>
{
    public override BaseReactorMetadata Extract(BaseBioReactor entity)
    {
        // _powerSource is only set in Start
        return new(entity.GetComponent<PowerSource>().power, entity._toConsume);
    }
}

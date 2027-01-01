using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class RegeneratePowerSourceMetadataExtractor : EntityMetadataExtractor<RegeneratePowerSource, PowerSourceMetadata>
{
    public override PowerSourceMetadata Extract(RegeneratePowerSource entity)
    {
        return new(entity.powerSource.power);
    }
}

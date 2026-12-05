using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class SeaEmperorBabyMetadataExtractor : EntityMetadataExtractor<SeaEmperorBaby, SeaEmperorBabyMetadata>
{
    public override SeaEmperorBabyMetadata Extract(SeaEmperorBaby baby)
    {
        return Resolve<SeaEmperorBabies>().Extract(baby);
    }
}

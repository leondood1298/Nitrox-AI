using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

// Keeps a creature's infection and enzyme when it becomes an item and comes back out
public class CreatureInfectionMetadataExtractor : EntityMetadataExtractor<InfectedMixin, CreatureInfectionMetadata>
{
    public override CreatureInfectionMetadata Extract(InfectedMixin infectedMixin)
    {
        return Resolve<CreatureInfections>().GetDecidedState(infectedMixin);
    }
}

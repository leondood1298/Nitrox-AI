using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class DrillableMetadataExtractor : EntityMetadataExtractor<Drillable, DrillableMetadata>
{
    public override DrillableMetadata Extract(Drillable entity)
    {
        // Drillable.Start fills the chunk health; a deposit extracted before that (one just made by the spawn command) has
        // nothing to tell yet, and the first drill sends its real state.
        if (entity.health == null)
        {
            return null;
        }
        return new(entity.health, entity.timeLastDrilled);
    }
}

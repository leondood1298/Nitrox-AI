using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class WaterParkCreatureMetadataExtractor : EntityMetadataExtractor<WaterParkCreature, WaterParkCreatureMetadata>
{
    public override WaterParkCreatureMetadata Extract(WaterParkCreature entity)
    {
        bool isAlive = !entity.TryGetComponent(out LiveMixin liveMixin) || liveMixin.IsAlive();
        if (!HasGrowthToKeep(entity.age, isAlive))
        {
            return null;
        }
        CreatureInfections creatureInfections = Resolve<CreatureInfections>();
        return new(entity.age, entity.matureTime, entity.timeNextBreed, entity.bornInside, creatureInfections.GetDecidedAmount(entity), creatureInfections.GetDecidedEnzymeEndTime(entity));
    }

    // A dead fish keeps its decay (EatableMetadata) in the entity's one metadata slot instead
    public static bool HasGrowthToKeep(float age, bool isAlive) => age != -1 && isAlive;
}

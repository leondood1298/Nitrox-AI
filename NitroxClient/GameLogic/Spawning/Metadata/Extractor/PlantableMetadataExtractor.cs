using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class PlantableMetadataExtractor(FruitPlantMetadataExtractor fruitPlantMetadataExtractor) : EntityMetadataExtractor<Plantable, PlantableMetadata>
{
    private readonly FruitPlantMetadataExtractor fruitPlantMetadataExtractor = fruitPlantMetadataExtractor;

    public override PlantableMetadata Extract(Plantable plantable)
    {
        return Extract(plantable, null);
    }

    public PlantableMetadata Extract(Plantable plantable, FruitPlant changedFruitPlant)
    {
        // An entity has one metadata slot: a plantable food that is carried keeps its decay there (EatableMetadata)
        if (!HasStateToKeep(plantable.currentPlanter))
        {
            return null;
        }

        // Default value for no progress is -1
        PlantableMetadata metadata = new(plantable.growingPlant ? plantable.growingPlant.timeStartGrowth : -1, plantable.GetSlotID());

        // TODO: Refer to the TODO in PlantableMetadata
        if (changedFruitPlant)
        {
            metadata.FruitPlantMetadata = fruitPlantMetadataExtractor.Extract(changedFruitPlant);
        }
        if (plantable.linkedGrownPlant)
        {
            if (!changedFruitPlant && plantable.linkedGrownPlant.TryGetComponent(out FruitPlant fruitPlant))
            {
                metadata.FruitPlantMetadata = fruitPlantMetadataExtractor.Extract(fruitPlant);
            }
            if (plantable.linkedGrownPlant.TryGetComponent(out LiveMixin liveMixin) && liveMixin.health > 0f)
            {
                metadata.Health = liveMixin.health;
            }
        }

        return metadata;
    }

    // Like Plantable.OnProtoSerialize, which stores the age only while planted
    public static bool HasStateToKeep(bool isInPlanter) => isInPlanter;
}

using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class MedicalCabinetMetadataExtractor : EntityMetadataExtractor<MedicalCabinet, MedicalCabinetMetadata>
{
    public override MedicalCabinetMetadata Extract(MedicalCabinet cabinet)
    {
        // No state until MedicalCabinet.Start has run
        if (cabinet.timeSpawnMedKit < 0)
        {
            return null;
        }

        // Taking the medkit closes the door two seconds later (MedicalCabinet.OnHandClick); others should see that door
        bool doorOpen = cabinet.IsInvoking(nameof(MedicalCabinet.ToggleDoorState)) ? !cabinet.doorOpen : cabinet.doorOpen;
        return new MedicalCabinetMetadata(doorOpen, cabinet.hasMedKit, cabinet.timeSpawnMedKit);
    }
}

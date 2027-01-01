using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class SealedDoorMetadataProcessor : EntityMetadataProcessor<SealedDoorMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, SealedDoorMetadata metadata)
    {
        Log.Debug($"Received door metadata change for {gameObject.name} with data of {metadata}");

        ApplySealedState(gameObject.GetComponent<Sealed>(), metadata.Sealed, metadata.OpenedAmount);
    }

    public static void ApplySealedState(Sealed sealedObject, bool isSealed, float openedAmount)
    {
        // When two players cut one door, a report can be older than our own last cut
        if (openedAmount < sealedObject.openedAmount)
        {
            return;
        }

        sealedObject._sealed = isSealed;
        sealedObject.openedAmount = openedAmount;

        LaserCutObject laseredObject = sealedObject.GetComponent<LaserCutObject>();

        if (laseredObject && isSealed)
        {
            laseredObject.lastCutValue = openedAmount;
            laseredObject.ActivateFX();
        }
    }
}

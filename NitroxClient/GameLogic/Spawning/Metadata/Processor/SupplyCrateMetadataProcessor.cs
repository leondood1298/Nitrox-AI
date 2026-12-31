using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class SupplyCrateMetadataProcessor : EntityMetadataProcessor<SupplyCrateMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, SupplyCrateMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out SupplyCrate crate))
        {
            Log.Error($"[{nameof(SupplyCrateMetadataProcessor)}] Could not find a SupplyCrate on {gameObject.name}");
            return;
        }

        if (gameObject.TryGetComponent(out Sealed sealedCrate))
        {
            SealedDoorMetadataProcessor.ApplySealedState(sealedCrate, metadata.Sealed, metadata.OpenedAmount);
        }

        // The game never closes a crate once it is open
        if (!metadata.Open || crate.open)
        {
            return;
        }

        Animation animation = crate.GetComponentInChildren<Animation>();
        bool initialSyncCompleted = Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted;
        if (animation && IsOpenedInSight(initialSyncCompleted, Resolve<Entities>().SpawningEntities))
        {
            using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
            {
                crate.ToggleOpenState();
            }
            return;
        }

        crate.open = true;
        if (crate.setActiveOnOpen)
        {
            crate.setActiveOnOpen.SetActive(true);
        }
        // What SupplyCrate.Start does with a crate loaded open
        if (animation)
        {
            animation.Play(crate.snapOpenOnLoad);
        }
    }

    // Only a crate opened in front of a player who already plays shows and plays the opening
    internal static bool IsOpenedInSight(bool initialSyncCompleted, bool spawningEntities)
    {
        return initialSyncCompleted && !spawningEntities;
    }
}

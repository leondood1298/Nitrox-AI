using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class DrillableMetadataProcessor : EntityMetadataProcessor<DrillableMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, DrillableMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out Drillable drillable))
        {
            Log.Error($"Could not find Drillable on {gameObject.name}");
            return;
        }

        // Saves made before the extractor skipped undrilled deposits can hold a metadata without chunk health: nothing to apply
        if (metadata.ChunkHealth == null)
        {
            return;
        }

        drillable.timeLastDrilled = metadata.TimeLastDrilled;

        // Before Drillable.Start the game has no chunk health yet; Start keeps the one given here and shows the chunks to match
        if (drillable.health == null)
        {
            drillable.health = (float[])metadata.ChunkHealth.Clone();
            return;
        }

        if (drillable.health.Length != metadata.ChunkHealth.Length)
        {
            Log.Error($"Malformed drillable metadata: expected {drillable.health.Length} entries, got {metadata.ChunkHealth.Length}");
            return;
        }

        // Updates health of each node and spawns VFX as if each node had been drilled
        // by the packet's given amounts in the order they are stored. See Drillable.OnDrill

        float totalHealth = drillable.health.Sum();
        // When two players drill one deposit, a report can be older than our own last hit. Only a whole deposit is ever restored (Drillable.Restore)
        bool isRestored = totalHealth <= 0 && metadata.ChunkHealth.All(chunkHealth => chunkHealth > 0);

        for (int i = 0; i < drillable.health.Length; i++)
        {
            float chunkHealth = isRestored ? metadata.ChunkHealth[i] : Mathf.Min(drillable.health[i], metadata.ChunkHealth[i]);
            Vector3 chunkPos = UWE.Utils.GetEncapsulatedAABB(drillable.renderers[i].gameObject).center;

            if (drillable.health[i] > 0 && chunkHealth <= 0)
            {
                drillable.renderers[i].gameObject.SetActive(false);
                drillable.SpawnFX(drillable.breakFX, chunkPos);
            }
            else if (drillable.health[i] <= 0 && chunkHealth > 0)
            {
                drillable.renderers[i].gameObject.SetActive(true);
            }

            float oldTotalHealth = totalHealth;
            totalHealth -= drillable.health[i];
            totalHealth += chunkHealth;

            drillable.health[i] = chunkHealth;

            if (oldTotalHealth > 0 && totalHealth <= 0)
            {
                drillable.SpawnFX(drillable.breakAllFX, chunkPos);

                // Only use of Drillable.onDrilled, saves having to use reflection to invoke it
                if (drillable.TryGetComponentInParent(out AnteChamber antechamber))
                {
                    antechamber.OnDrilled(drillable);
                }
            }
        }
    }
}

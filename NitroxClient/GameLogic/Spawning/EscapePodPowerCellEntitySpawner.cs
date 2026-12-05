using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning;

/// <summary>
///     Gives a Lifepod power cell's PowerSource its entity's id, finding it by index among the pod's RegeneratePowerSource components.
/// </summary>
public class EscapePodPowerCellEntitySpawner(EntityMetadataManager entityMetadataManager) : SyncEntitySpawner<EscapePodPowerCellEntity>
{
    private readonly EntityMetadataManager entityMetadataManager = entityMetadataManager;
    private bool missingCellReported;

    protected override IEnumerator SpawnAsync(EscapePodPowerCellEntity entity, TaskResult<Optional<GameObject>> result)
    {
        SpawnSync(entity, result);
        yield break;
    }

    protected override bool SpawnSync(EscapePodPowerCellEntity entity, TaskResult<Optional<GameObject>> result)
    {
        result.Set(Optional.Empty);
        if (!NitroxEntity.TryGetObjectFrom(entity.ParentId, out GameObject pod))
        {
            Log.Error($"[{nameof(EscapePodPowerCellEntitySpawner)}] The escape pod {entity.ParentId} of power cell {entity.Id} is not there");
            return true;
        }

        RegeneratePowerSource[] cells = pod.GetComponentsInChildren<RegeneratePowerSource>(true);
        PowerSource powerSource = entity.CellIndex >= 0 && entity.CellIndex < cells.Length ? cells[entity.CellIndex].powerSource : null;
        if (!powerSource)
        {
            // The cell then stays local to this client
            if (!missingCellReported)
            {
                missingCellReported = true;
                Log.Warn($"[{nameof(EscapePodPowerCellEntitySpawner)}] The escape pod has no power cell {entity.CellIndex} (it has {cells.Length}); it is not synchronized");
            }
            return true;
        }

        NitroxEntity.SetNewId(powerSource.gameObject, entity.Id);
        // At once: with an id the simulating client reports its level within a second (PowerSource_UpdateConnectionCallback_Patch)
        entityMetadataManager.ApplyMetadata(powerSource.gameObject, entity.Metadata, spawnContinues: true);
        result.Set(Optional.Of(powerSource.gameObject));
        return true;
    }

    protected override bool SpawnsOwnChildren(EscapePodPowerCellEntity entity) => false;
}

using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class CyclopsDamagePointRepairProcessor(LiveMixinManager liveMixinManager, SimulationOwnership simulationOwnership, EntityMetadataManager entityMetadataManager, Entities entities)
    : IClientPacketProcessor<CyclopsDamagePointRepair>
{
    private readonly LiveMixinManager liveMixinManager = liveMixinManager;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly EntityMetadataManager entityMetadataManager = entityMetadataManager;
    private readonly Entities entities = entities;

    public Task Process(ClientProcessorContext context, CyclopsDamagePointRepair packet)
    {
        // Closed here already, or the Cyclops is not loaded: it spawns with the health the server keeps
        if (!NitroxEntity.TryGetComponentFrom(packet.Id, out CyclopsDamagePoint damagePoint))
        {
            return Task.CompletedTask;
        }
        // Through LiveMixin.AddHealth: the welds that fill the breach close it here too (CyclopsDamagePoint.OnRepair)
        LiveMixin liveMixin = damagePoint.liveMixin;
        SubRoot subRoot = damagePoint.manager.subRoot;
        liveMixinManager.SyncRemoteHealth(liveMixin, Mathf.Min(liveMixin.health + packet.Amount, liveMixin.maxHealth));

        // Closing it raised the hull (CyclopsExternalDamageManager.RepairPoint), which is not reported during a remote change
        if (liveMixin.IsFullHealth() && subRoot.TryGetIdOrWarn(out NitroxId subId) && simulationOwnership.HasAnyLockType(subId))
        {
            Optional<EntityMetadata> metadata = entityMetadataManager.Extract(subRoot.gameObject);
            if (metadata.HasValue)
            {
                entities.BroadcastMetadataUpdate(subId, metadata.Value);
            }
        }
        return Task.CompletedTask;
    }
}

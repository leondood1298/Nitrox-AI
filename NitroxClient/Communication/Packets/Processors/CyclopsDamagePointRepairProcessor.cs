using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
///     A remote player's weld on a breach of a Cyclops, added to the local copy of the breach.
/// </summary>
internal sealed class CyclopsDamagePointRepairProcessor(LiveMixinManager liveMixinManager) : IClientPacketProcessor<CyclopsDamagePointRepair>
{
    private readonly LiveMixinManager liveMixinManager = liveMixinManager;

    public Task Process(ClientProcessorContext context, CyclopsDamagePointRepair packet)
    {
        // Closed here already, or the Cyclops is not loaded: it spawns with the health the server keeps
        if (!NitroxEntity.TryGetComponentFrom(packet.Id, out CyclopsDamagePoint damagePoint))
        {
            return Task.CompletedTask;
        }
        // Through LiveMixin.AddHealth: the welds that fill the breach close it here too (CyclopsDamagePoint.OnRepair)
        LiveMixin liveMixin = damagePoint.liveMixin;
        liveMixinManager.SyncRemoteHealth(liveMixin, Mathf.Min(liveMixin.health + packet.Amount, liveMixin.maxHealth));
        return Task.CompletedTask;
    }
}

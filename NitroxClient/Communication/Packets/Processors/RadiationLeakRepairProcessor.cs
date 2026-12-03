using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
///     Another player's weld on a radiation leak, added to this game's copy of the leak.
/// </summary>
internal sealed class RadiationLeakRepairProcessor(LiveMixinManager liveMixinManager) : IClientPacketProcessor<RadiationLeakRepair>
{
    private readonly LiveMixinManager liveMixinManager = liveMixinManager;

    public Task Process(ClientProcessorContext context, RadiationLeakRepair packet)
    {
        // Not loaded here: the leak spawns with the health the server keeps
        if (!NitroxEntity.TryGetObjectFrom(packet.Id, out GameObject gameObject) || !gameObject.TryGetComponent(out LiveMixin liveMixin))
        {
            return Task.CompletedTask;
        }
        // Through LiveMixin.AddHealth, which runs RadiationLeak.OnHealDamage (the leak's look and the "leaks fixed" line)
        liveMixinManager.SyncRemoteHealth(liveMixin, Mathf.Min(liveMixin.health + packet.Amount, liveMixin.maxHealth));
        return Task.CompletedTask;
    }
}

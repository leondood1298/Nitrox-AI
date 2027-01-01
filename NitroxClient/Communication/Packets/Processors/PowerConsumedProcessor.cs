using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PowerConsumedProcessor(SimulationOwnership simulationOwnership) : IClientPacketProcessor<PowerConsumed>
{
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;

    public Task Process(ClientProcessorContext context, PowerConsumed packet)
    {
        if (!simulationOwnership.HasAnyLockType(packet.PowerOwnerId) || !NitroxEntity.TryGetComponentFrom(packet.PowerOwnerId, out PowerRelay powerRelay))
        {
            Log.Error($"[{nameof(PowerConsumedProcessor)}] Could not find the lock or the {nameof(PowerRelay)} of {packet.PowerOwnerId}");
            return Task.CompletedTask;
        }

        powerRelay.ConsumeEnergy(packet.Amount, out _);
        return Task.CompletedTask;
    }
}

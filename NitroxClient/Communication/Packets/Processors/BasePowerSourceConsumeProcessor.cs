using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class BasePowerSourceConsumeProcessor(SimulationOwnership simulationOwnership, BasePowerSources basePowerSources) : IClientPacketProcessor<BasePowerSourceConsume>
{
    public Task Process(ClientProcessorContext context, BasePowerSourceConsume packet)
    {
        bool sourceObjectExists = NitroxEntity.TryGetComponentFrom(packet.SourceId, out PowerSource powerSource);
        bool finishedLoading = Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted && !BasePowerSources.IsRebuildingBases();
        switch (basePowerSources.DecideForwardedDraw(packet.SourceId, simulationOwnership.HasAnyLockType(packet.SourceId), sourceObjectExists, finishedLoading))
        {
            case ForwardedDraw.APPLY:
                // Not ModifyPower: the game ignores that in modes without power requirements
                powerSource.SetPower(Mathf.Max(0f, powerSource.power - packet.Amount));
                break;
            case ForwardedDraw.HAND_BACK:
                Log.Warn($"[{nameof(BasePowerSourceConsumeProcessor)}] Power source {packet.SourceId} does not exist on this client; handing its simulation back");
                simulationOwnership.StopSimulatingEntity(packet.SourceId);
                context.Send(new SimulationOwnershipRelease(packet.SourceId));
                break;
            default:
                // Simulation moved while the request travelled; dropping a fraction of a second of draw is the smaller error
                break;
        }
        return Task.CompletedTask;
    }
}

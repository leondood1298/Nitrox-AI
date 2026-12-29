using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class DisconnectProcessor(PlayerManager remotePlayerManager, RemoteHeldItems remoteHeldItems, FireExtinguishers fireExtinguishers, Fires fires) : IClientPacketProcessor<Disconnect>
{
    private readonly PlayerManager remotePlayerManager = remotePlayerManager;
    private readonly RemoteHeldItems remoteHeldItems = remoteHeldItems;
    private readonly FireExtinguishers fireExtinguishers = fireExtinguishers;
    private readonly Fires fires = fires;

    public Task Process(ClientProcessorContext context, Disconnect disconnect)
    {
        // Their held-item updates still waiting for an item are dropped, and an extinguisher they sprayed stops
        Optional<NitroxId> heldItemId = remoteHeldItems.Forget(disconnect.SessionId);
        if (heldItemId.HasValue)
        {
            fireExtinguishers.StopUsing(heldItemId.Value);
        }
        fires.ForgetPlayer(disconnect.SessionId);

        remotePlayerManager.SchedulePlayerRemoval(disconnect.SessionId);
        return Task.CompletedTask;
    }
}

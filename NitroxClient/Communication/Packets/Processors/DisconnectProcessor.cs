using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.HUD;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class DisconnectProcessor(PlayerManager remotePlayerManager, PlayerVitalsManager vitalsManager, RemoteHeldItems remoteHeldItems, FireExtinguishers fireExtinguishers, Fires fires)
    : IClientPacketProcessor<Disconnect>
{
    private readonly PlayerManager remotePlayerManager = remotePlayerManager;
    private readonly PlayerVitalsManager vitalsManager = vitalsManager;
    private readonly RemoteHeldItems remoteHeldItems = remoteHeldItems;
    private readonly FireExtinguishers fireExtinguishers = fireExtinguishers;
    private readonly Fires fires = fires;

    public Task Process(ClientProcessorContext context, Disconnect disconnect)
    {
        // TODO: don't remove right away... maybe grey out and start
        //      a coroutine to finally remove.
        vitalsManager.RemoveForPlayer(disconnect.SessionId);
        remotePlayerManager.Departed(disconnect.SessionId);

        // Their held-item updates still waiting for an item are dropped, and an extinguisher they sprayed stops
        Optional<NitroxId> heldItemId = remoteHeldItems.Forget(disconnect.SessionId);
        if (heldItemId.HasValue)
        {
            fireExtinguishers.StopUsing(heldItemId.Value);
        }
        fires.ForgetPlayer(disconnect.SessionId);

        Optional<RemotePlayer> remotePlayer = remotePlayerManager.Find(disconnect.SessionId);
        if (remotePlayer.HasValue)
        {
            // The player is removed whatever their leaving does to what they were in: a failure here once left them as a
            // ghost entry, and their next session as a frozen second body
            try
            {
                remotePlayer.Value.PlayerDisconnectEvent.Trigger(remotePlayer.Value);
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, $"Error while {remotePlayer.Value.PlayerName} was leaving what they were in");
            }
            remotePlayerManager.RemovePlayer(disconnect.SessionId);
            Log.Info($"{remotePlayer.Value.PlayerName} disconnected");
            Log.InGame(Language.main.Get("Nitrox_PlayerDisconnected").Replace("{PLAYER}", remotePlayer.Value.PlayerName));
        }
        return Task.CompletedTask;
    }
}

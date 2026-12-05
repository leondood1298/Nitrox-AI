using System.Collections.Generic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;

namespace NitroxClient.GameLogic;

/// <summary>
///     Syncs TeleporterManager's active set: a teleporter reads it when it spawns, and only loaded teleporters hear of an activation.
/// </summary>
public class PrecursorTeleporters
{
    private readonly IPacketSender packetSender;

    public PrecursorTeleporters(IPacketSender packetSender)
    {
        this.packetSender = packetSender;
    }

    // Called before the game adds the identifier to its active teleporters.
    public void BroadcastActivation(string identifier)
    {
        if (TeleporterManager.main && !TeleporterManager.main.activeTeleporters.Contains(identifier))
        {
            packetSender.Send(new TeleporterActivated(identifier));
        }
    }

    public void ActivateFromRemote(string identifier)
    {
        if (!TeleporterManager.main)
        {
            Log.Error($"[{nameof(PrecursorTeleporters)}] No TeleporterManager to activate teleporter {identifier}");
            return;
        }

        // The loaded teleporters report their opening themselves, and the player who activated them already did
        using (PacketSuppressor<TeleporterActivated>.Suppress())
        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            TeleporterManager.ActivateTeleporter(identifier);
        }
    }

    public void SetActive(IEnumerable<string> identifiers)
    {
        if (!TeleporterManager.main)
        {
            Log.Error($"[{nameof(PrecursorTeleporters)}] No TeleporterManager to restore the active teleporters in");
            return;
        }

        foreach (string identifier in identifiers)
        {
            TeleporterManager.main.activeTeleporters.Add(identifier);
        }
    }
}

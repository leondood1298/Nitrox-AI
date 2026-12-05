using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     Syncs a beacon's label and humming, which the item flow does not carry.
/// </summary>
public class Beacons
{
    private readonly Entities entities;

    // Inside Beacon.Awake, Start or OnProtoDeserialize, which set the label the beacon already has: not a rename
    private int naming;

    private bool starting => naming > 0;

    public Beacons(Entities entities)
    {
        this.entities = entities;
    }

    // Sent from where the label is set, to cover every way of entering it (the game's text box, a VR keyboard)
    internal static bool ShouldBroadcastLabel(string oldLabel, string newLabel, bool starting, bool joined, bool fromServer)
    {
        return joined && !starting && !fromServer && oldLabel != newLabel;
    }

    public void StartBegins() => naming++;

    public void StartEnds() => naming = Math.Max(0, naming - 1);

    public void LabelSet(BeaconLabel beaconLabel, string oldLabel)
    {
        string newLabel = beaconLabel.GetLabel();
        Beacon beacon = beaconLabel.GetComponentInParent<Beacon>();
        // The game copies the shown label into Beacon.label only on save (Beacon.OnProtoSerialize), and Beacon.Start
        // and OnProtoDeserialize show Beacon.label again: until a save a renamed beacon would get its old name back
        if (beacon)
        {
            beacon.label = newLabel;
        }
        bool fromServer = PacketSuppressor<EntityMetadataUpdate>.IsSuppressed;
        bool send = ShouldBroadcastLabel(oldLabel, newLabel, starting, IsJoined(), fromServer);
        NitroxId? id = null;
        bool hasId = beacon && beacon.TryGetNitroxId(out id);
        if (oldLabel != newLabel)
        {
            Log.Info($"[BCN1] beacon {(hasId ? id!.ToString() : "-")} label '{oldLabel}' -> '{newLabel}' naming={starting} fromServer={fromServer} sent={send && hasId}");
        }
        if (send && hasId)
        {
            entities.EntityMetadataChanged(beacon, id!);
        }
    }

    // Beacon.Throw plays the hum on the thrower's client only, and the game never starts it for a loaded beacon
    internal static bool ShouldHum(bool alreadyHumming, bool held, bool inAContainer)
    {
        return !alreadyHumming && !held && !inAContainer;
    }

    public void Started(Beacon beacon)
    {
        if (!beacon.beaconOnLoop)
        {
            return;
        }
        Pickupable pickupable = beacon.pickupable;
        bool held = pickupable && pickupable.attached;
        bool inAContainer = pickupable && pickupable.inventoryItem != null;
        if (ShouldHum(beacon.beaconOnLoop.playing, held, inAContainer))
        {
            beacon.beaconOnLoop.Play();
        }
    }

    private static bool IsJoined() => Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted;
}

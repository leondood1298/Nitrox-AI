using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     Shares what a player does with a beacon that the item flow does not carry: its label and its humming.
/// </summary>
public class Beacons
{
    private readonly Entities entities;

    /// <summary>
    ///     Inside Beacon.Awake, Start or OnProtoDeserialize, which set the label the beacon already has (from its metadata,
    ///     its saved data, or the default name a new beacon gets). None of them is a rename.
    /// </summary>
    private int naming;

    private bool starting => naming > 0;

    public Beacons(Entities entities)
    {
        this.entities = entities;
    }

    /// <summary>
    ///     A label is sent from where it is set, so that every way of entering it is covered (the game's text box, a VR
    ///     keyboard), but only when it changed and only after joining: Beacon.Start and loading set the label it already
    ///     had, and a label applied from the server (the metadata processor suppresses metadata updates meanwhile) is not
    ///     sent back.
    /// </summary>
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
        // The game copies the shown label into Beacon.label only when it saves (Beacon.OnProtoSerialize), and Beacon.Start
        // and OnProtoDeserialize show Beacon.label again: until a save, a renamed beacon would get its old name back from
        // them. Kept in step here, the beacon keeps its name as it does in the game, where it is never reloaded unsaved.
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
            // Beacon diagnostics: every change of a beacon's shown name, where it came from and whether it was sent
            Log.Info($"[BCN1] beacon {(hasId ? id!.ToString() : "-")} label '{oldLabel}' -> '{newLabel}' naming={starting} fromServer={fromServer} sent={send && hasId}");
        }
        if (send && hasId)
        {
            entities.EntityMetadataChanged(beacon, id!);
        }
    }

    /// <summary>
    ///     A beacon hums once thrown (Beacon.Throw plays its loop), in the thrower's game only; the game never starts the
    ///     loop of a beacon it loads. A beacon that starts lying in the world was thrown, here or by another player, before
    ///     or after this player joined: it hums in every game alike. One held or kept in an inventory or locker is silent.
    /// </summary>
    internal static bool ShouldHum(bool alreadyHumming, bool held, bool inAContainer)
    {
        return !alreadyHumming && !held && !inAContainer;
    }

    public void Started(Beacon beacon)
    {
        // No check that the join is done: the beacons of the world are spawned, and start, while joining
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

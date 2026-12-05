using System;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     The PDA's unread markers, which the server keeps for each player since the initial sync rebuilds the PDA through the game's own calls.
/// </summary>
public class PdaNotifications
{
    private readonly IPacketSender packetSender;

    public PdaNotifications(IPacketSender packetSender)
    {
        this.packetSender = packetSender;
    }

    public void Changed(NotificationManager.Group group, string key, bool unread)
    {
        // While joining, the stored markers are restored after the PDA is rebuilt
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || !PdaNotification.IsKept((int)group))
        {
            return;
        }
        packetSender.Send(new PdaNotificationChanged(new PdaNotification((PdaNotificationGroup)group, key), unread));
    }

    public void Restore(List<PdaNotification> stored, ISet<PdaNotification> ofSnapshotEntries)
    {
        NotificationManager manager = NotificationManager.main;
        if (!manager)
        {
            Log.Error($"[{nameof(PdaNotifications)}] No NotificationManager to restore {stored.Count} unread PDA markers into");
            return;
        }

        // PDALog.Deserialize took the log's clock before the initial sync set the game time; its next update would mark
        // every entry written in between as new. The stored markers say which are.
        if (DayNightCycle.main)
        {
            PDALog.time = GetLogClock(DayNightCycle.main.timePassedAsFloat, PDALog.entries.Values.Select(entry => entry.timestamp));
        }

        List<PdaNotification> current = manager.notifications.Keys
                                               .Where(id => PdaNotification.IsKept((int)id.group))
                                               .Select(id => new PdaNotification((PdaNotificationGroup)id.group, id.key))
                                               .ToList();
        Compare(current, stored, ofSnapshotEntries, out List<PdaNotification> toRemove, out List<PdaNotification> toAdd);

        using (PacketSuppressor<PdaNotificationChanged>.Suppress())
        {
            foreach (PdaNotification notification in toRemove)
            {
                manager.Remove((NotificationManager.Group)notification.Group, notification.Key);
            }

            NotificationManager.SerializedData data = new();
            foreach (PdaNotification notification in toAdd)
            {
                float duration = GetDuration(notification.Group);
                data.notifications[new NotificationManager.NotificationId((NotificationManager.Group)notification.Group, notification.Key)] =
                    new NotificationManager.NotificationData { duration = duration, timeLeft = duration };
            }
            // The game's own restore leaves out markers of what it does not have, such as a blueprint that cannot be built.
            manager.Deserialize(data);
        }

        foreach (PdaNotification notification in toAdd)
        {
            if (!manager.Contains((NotificationManager.Group)notification.Group, notification.Key))
            {
                packetSender.Send(new PdaNotificationChanged(notification, false));
            }
        }
        Log.Info($"Restored {stored.Count} unread PDA markers ({toAdd.Count} added, {toRemove.Count} removed)");
    }

    // A marker of an entry the snapshot does not have is kept: the entry came by packet while joining.
    internal static void Compare(IEnumerable<PdaNotification> current, IEnumerable<PdaNotification> stored, ISet<PdaNotification> ofSnapshotEntries, out List<PdaNotification> toRemove,
                                 out List<PdaNotification> toAdd)
    {
        HashSet<PdaNotification> currentSet = [.. current];
        HashSet<PdaNotification> storedSet = [.. stored];
        toRemove = currentSet.Where(notification => !storedSet.Contains(notification) && ofSnapshotEntries.Contains(notification)).ToList();
        toAdd = storedSet.Where(notification => !currentSet.Contains(notification)).ToList();
    }

    internal static HashSet<PdaNotification> GetMarkersOfEntries(IEnumerable<string> techTypeKeys, IEnumerable<string> logKeys, IEnumerable<string> encyclopediaKeys)
    {
        HashSet<PdaNotification> markers = [];
        markers.UnionWith(techTypeKeys.SelectMany(PdaNotification.ForBlueprint));
        markers.UnionWith(logKeys.Select(key => new PdaNotification(PdaNotificationGroup.LOG, key)));
        markers.UnionWith(encyclopediaKeys.Select(key => new PdaNotification(PdaNotificationGroup.ENCYCLOPEDIA, key)));
        return markers;
    }

    public static HashSet<PdaNotification> GetMarkersOfEntries(InitialPlayerSync sync)
    {
        InitialPDAData pdaData = sync.PDAData;
        return GetMarkersOfEntries(pdaData.KnownTechTypes.Select(techType => techType.ToUnity().EncodeKey()),
                                   pdaData.PDALogEntries.Select(entry => entry.Key),
                                   pdaData.EncyclopediaEntries.Concat(sync.CollectedTimeCapsules.Select(capsule => capsule.Id)));
    }

    internal static float GetLogClock(float now, IEnumerable<float> entryTimes)
    {
        return entryTimes.Aggregate(now, Math.Max);
    }

    // A game clock correction can move it back, and PDALog.OnUpdate would mark every entry since then as new again.
    public static bool MayAdvanceLogClock()
    {
        return !DayNightCycle.main || DayNightCycle.main.timePassedAsFloat >= PDALog.time;
    }

    // As the game gives it in KnownTech.UnreadAdd, PDALog.Add and PDAEncyclopedia.Add.
    internal static float GetDuration(PdaNotificationGroup group)
    {
        return group switch
        {
            PdaNotificationGroup.BUILDER or PdaNotificationGroup.CRAFT_TREE => 2f,
            _ => 3f
        };
    }
}

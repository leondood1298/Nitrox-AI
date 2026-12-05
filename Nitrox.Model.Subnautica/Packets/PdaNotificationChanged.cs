using System;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

// A player's PDA got or lost an unread marker; each player has their own
[Serializable]
public class PdaNotificationChanged : Packet
{
    public PdaNotification Notification { get; }
    public bool Unread { get; }

    public PdaNotificationChanged(PdaNotification notification, bool unread)
    {
        Notification = notification;
        Unread = unread;
    }
}

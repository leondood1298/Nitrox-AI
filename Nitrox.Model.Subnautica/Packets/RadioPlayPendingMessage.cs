using System;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class RadioPlayPendingMessage : Packet
{
    // Queues can differ between clients, so receivers play this one rather than the first in their queue
    public string MessageKey { get; }

    public RadioPlayPendingMessage(string messageKey)
    {
        MessageKey = messageKey;
    }
}

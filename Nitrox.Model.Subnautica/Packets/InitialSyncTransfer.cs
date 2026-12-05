using System;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Sent before a large InitialPlayerSync with its size, so the joining client can show progress
[Serializable]
public sealed class InitialSyncTransfer : Packet
{
    public const int ANNOUNCED_FROM_BYTES = 64 * 1024;

    public int Bytes { get; }

    public InitialSyncTransfer(int bytes)
    {
        Bytes = bytes;
    }
}

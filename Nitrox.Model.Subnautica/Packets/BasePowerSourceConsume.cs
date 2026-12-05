using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Energy taken from a base power source another client simulates; passed on to that client
[Serializable]
public sealed class BasePowerSourceConsume : Packet
{
    public NitroxId SourceId { get; }
    public float Amount { get; }

    public BasePowerSourceConsume(NitroxId sourceId, float amount)
    {
        SourceId = sourceId;
        Amount = amount;
    }
}

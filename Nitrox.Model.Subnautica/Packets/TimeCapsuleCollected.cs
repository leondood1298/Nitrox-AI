using System;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Carries the capsule's content as the collecting client fetched it, as only that client has it.
/// </summary>
[Serializable]
public class TimeCapsuleCollected : Packet
{
    public CollectedTimeCapsule Capsule { get; }

    public TimeCapsuleCollected(CollectedTimeCapsule capsule)
    {
        Capsule = capsule;
    }
}

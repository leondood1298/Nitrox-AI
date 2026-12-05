using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.Packets;

// The server adds up the laser cuts of several players; Finish goes to the player whose cut completed the total
[Serializable]
public class SealedCut : Packet
{
    public NitroxId Id { get; }

    // Cut since the sender's last report
    public float Amount { get; }

    // Sealed.maxOpenedAmount, a prefab value the server does not have
    public float MaxAmount { get; }

    // For a server that has none stored yet; not passed on
    public EntityMetadata? State { get; }

    public bool Finish { get; }

    public SealedCut(NitroxId id, float amount, float maxAmount, EntityMetadata? state, bool finish)
    {
        Id = id;
        Amount = amount;
        MaxAmount = maxAmount;
        State = state;
        Finish = finish;
    }

    public override string ToString()
    {
        return $"[{nameof(SealedCut)} Id: {Id}, Amount: {Amount}, MaxAmount: {MaxAmount}, Finish: {Finish}]";
    }
}

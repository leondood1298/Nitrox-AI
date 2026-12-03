using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Cutting into something sealed with a laser cutter (a wreck's door, a sealed supply crate). Several players can cut
///     the same thing at once: each game sends what it cut, the server adds it all up, passes each cut on to the others,
///     and decides when the thing is cut open.
/// </summary>
/// <remarks>
///     From a game: <see cref="Amount" /> cut there since its last report. From the server to the others: another
///     player's cut, to add. From the server to the player whose cut completed the total: <see cref="Finish" />, open it
///     now (the others get the open state as metadata at the same moment).
/// </remarks>
[Serializable]
public class SealedCut : Packet
{
    public NitroxId Id { get; }

    public float Amount { get; }

    /// <summary>
    ///     The amount at which the thing is cut open (Sealed.maxOpenedAmount, a prefab value the server does not have).
    /// </summary>
    public float MaxAmount { get; }

    /// <summary>
    ///     The sending game's state of the thing, for a server that has none stored yet. Not passed on.
    /// </summary>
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

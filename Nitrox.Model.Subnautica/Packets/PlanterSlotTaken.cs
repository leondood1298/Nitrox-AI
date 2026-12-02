using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     From the server to one player: the slot of a planter that this player's game planted a seed in was taken by
///     another player's plant a moment before (the same slot, or a large plant's slot over a small one's). The server
///     gave the seed another slot, which the others are sent with the seed; the game moves its seed there. When the planter
///     is full, the game gives the seed back to its player.
/// </summary>
[Serializable]
public class PlanterSlotTaken : Packet
{
    /// <summary>
    ///     <see cref="NewSlotId" /> when the planter has no free slot of the seed's size left.
    /// </summary>
    public const int PLANTER_FULL = -1;

    /// <summary>
    ///     <see cref="NewSlotId" /> for a planter whose layout the server does not know: the game takes any free slot and
    ///     reports the seed again.
    /// </summary>
    public const int ANY_FREE_SLOT = -2;

    public NitroxId PlantableId { get; }
    public int SlotId { get; }

    /// <summary>
    ///     The slot the server keeps the seed in, or <see cref="PLANTER_FULL" />, or <see cref="ANY_FREE_SLOT" />.
    /// </summary>
    public int NewSlotId { get; }

    public PlanterSlotTaken(NitroxId plantableId, int slotId, int newSlotId)
    {
        PlantableId = plantableId;
        SlotId = slotId;
        NewSlotId = newSlotId;
    }
}

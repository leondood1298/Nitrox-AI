using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// The slot a seed was planted in was taken a moment before; the seed moves to NewSlotId, or goes back to its player when full
[Serializable]
public class PlanterSlotTaken : Packet
{
    public const int PLANTER_FULL = -1;

    // The server does not know the planter's layout: take any free slot and report the seed again
    public const int ANY_FREE_SLOT = -2;

    public NitroxId PlantableId { get; }
    public int SlotId { get; }

    public int NewSlotId { get; }

    public PlanterSlotTaken(NitroxId plantableId, int slotId, int newSlotId)
    {
        PlantableId = plantableId;
        SlotId = slotId;
        NewSlotId = newSlotId;
    }
}

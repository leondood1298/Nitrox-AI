using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

// Another player got first an item the local player already holds; corrected by a packet sent with this one
[Serializable]
public class ItemClaimLost : Packet
{
    public NitroxId ItemId { get; }
    public NitroxTechType TechType { get; }

    public string WinnerName { get; }

    // The item was made locally from a source and only exists here
    public bool RemoveLocalCopy { get; }

    // Kept for WinnerName for a while, as a fabricator's result is its crafter's for a few seconds
    public bool Reserved { get; }

    public ItemClaimLost(NitroxId itemId, NitroxTechType techType, string winnerName, bool removeLocalCopy, bool reserved)
    {
        ItemId = itemId;
        TechType = techType;
        WinnerName = winnerName;
        RemoveLocalCopy = removeLocalCopy;
        Reserved = reserved;
    }
}

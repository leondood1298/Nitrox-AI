using System;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class PickupItem : Packet
{
    public InventoryItemEntity Item { get; }

    // Set for an item made from a source; the server then decides whether this player got it
    public ItemSource? Source { get; }

    public PickupItem(InventoryItemEntity item, ItemSource? source = null)
    {
        Item = item;
        Source = source;
    }
}

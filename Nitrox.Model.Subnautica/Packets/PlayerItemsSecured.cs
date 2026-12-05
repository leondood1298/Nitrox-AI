using System;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// The player entered a base or vehicle, which secures their items against death (Inventory.SecureItems)
[Serializable]
public class PlayerItemsSecured : Packet
{
}

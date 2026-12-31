using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// A player body's metadata is the list of equipped items, also kept as Player.EquippedItems
internal static class PlayerMetadataAuthority
{
    /// <summary>
    ///     The body's list is what the other clients show; the player's own is what their client puts on at a join. Rebuilt at
    ///     each join so the two never differ.
    /// </summary>
    public static PlayerMetadata FromEquippedItems(IEnumerable<KeyValuePair<string, NitroxId>> equippedItems, Func<NitroxId, NitroxTechType?> techTypeOf, out List<string> unknownSlots)
    {
        List<PlayerMetadata.EquippedItem> items = [];
        unknownSlots = [];
        foreach (KeyValuePair<string, NitroxId> slotWithItem in equippedItems)
        {
            if (techTypeOf(slotWithItem.Value) is { } techType)
            {
                items.Add(new PlayerMetadata.EquippedItem(slotWithItem.Value, slotWithItem.Key, techType));
            }
            else
            {
                unknownSlots.Add(slotWithItem.Key);
            }
        }
        return new PlayerMetadata(items);
    }
}

using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     What a player's body may be told. Its metadata is the player's list of equipped items, which the server also keeps
///     as the player's own (Player.EquippedItems) and hands back when the player joins.
/// </summary>
internal static class PlayerMetadataAuthority
{
    /// <param name="entityIsPlayerBody">The entity is a player's body (a PlayerEntity).</param>
    /// <param name="metadataIsEquipment">The update is a list of equipped items (PlayerMetadata).</param>
    /// <param name="senderOwnsBody">The body is the sender's own.</param>
    /// <param name="senderHasJoined">The sender finished applying the state it was given on joining.</param>
    public static PlayerMetadataVerdict Judge(bool entityIsPlayerBody, bool metadataIsEquipment, bool senderOwnsBody, bool senderHasJoined)
    {
        if (!entityIsPlayerBody)
        {
            return metadataIsEquipment ? PlayerMetadataVerdict.NOT_ON_A_PLAYER : PlayerMetadataVerdict.NOT_PLAYER_STATE;
        }
        // The game finds a body's metadata by its first component that has some: the lungs' oxygen of a damage or heal
        // report would take the place of the equipment list, and the next join would then not show what is worn.
        if (!metadataIsEquipment)
        {
            return PlayerMetadataVerdict.NOT_EQUIPMENT;
        }
        if (!senderOwnsBody)
        {
            return PlayerMetadataVerdict.OTHER_PLAYERS_BODY;
        }
        // While joining, the game builds the player up from what it was sent; what it reports then is a player still
        // being put together, not something the player did.
        if (!senderHasJoined)
        {
            return PlayerMetadataVerdict.NOT_JOINED_YET;
        }
        return PlayerMetadataVerdict.ACCEPT;
    }

    /// <summary>
    ///     The body's equipment list as the player's own list of equipped items says it is. The body's list is what the
    ///     other games show; the player's own is what their game puts on at a join. A world saved before the body's list
    ///     was protected from damage reports holds the lungs' oxygen there instead, and the other players saw nothing
    ///     worn until that player swapped an item. Rebuilding it at each join keeps the two from ever telling apart.
    /// </summary>
    /// <param name="equippedItems">Slot to item, as the server keeps it for the player.</param>
    /// <param name="techTypeOf">The kind of a held item, or null when the server does not know the item.</param>
    /// <param name="unknownSlots">The slots whose item the server does not know; they are left out.</param>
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

internal enum PlayerMetadataVerdict
{
    /// <summary>
    ///     Neither a body nor an equipment list: none of this authority's business.
    /// </summary>
    NOT_PLAYER_STATE,
    ACCEPT,
    NOT_ON_A_PLAYER,
    NOT_EQUIPMENT,
    OTHER_PLAYERS_BODY,
    NOT_JOINED_YET
}

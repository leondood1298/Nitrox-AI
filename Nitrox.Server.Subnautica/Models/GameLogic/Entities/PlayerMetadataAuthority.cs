using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// A player body's metadata is the list of equipped items, also kept as Player.EquippedItems
internal static class PlayerMetadataAuthority
{
    public static PlayerMetadataVerdict Judge(bool entityIsPlayerBody, bool metadataIsEquipment, bool senderOwnsBody, bool senderHasJoined)
    {
        if (!entityIsPlayerBody)
        {
            return metadataIsEquipment ? PlayerMetadataVerdict.NOT_ON_A_PLAYER : PlayerMetadataVerdict.NOT_PLAYER_STATE;
        }
        // The game finds a body's metadata by its first component that has some, so the lungs' oxygen of a damage or heal
        // report would replace the equipment list
        if (!metadataIsEquipment)
        {
            return PlayerMetadataVerdict.NOT_EQUIPMENT;
        }
        if (!senderOwnsBody)
        {
            return PlayerMetadataVerdict.OTHER_PLAYERS_BODY;
        }
        // While joining, a client reports a player still being put together, not something the player did
        if (!senderHasJoined)
        {
            return PlayerMetadataVerdict.NOT_JOINED_YET;
        }
        return PlayerMetadataVerdict.ACCEPT;
    }
}

internal enum PlayerMetadataVerdict
{
    NOT_PLAYER_STATE,
    ACCEPT,
    NOT_ON_A_PLAYER,
    NOT_EQUIPMENT,
    OTHER_PLAYERS_BODY,
    NOT_JOINED_YET
}

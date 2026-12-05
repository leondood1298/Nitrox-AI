using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable, DataContract]
public class StalkerMetadata : CreatureMetadata
{
    // The body of the player the Stalker is friends with (CreatureFriend)
    [DataMember(Order = 1)]
    public Optional<NitroxId> FriendId { get; }

    // CreatureFriend.timeFriendshipEnd
    [DataMember(Order = 2)]
    public double FriendshipEndTime { get; }

    [IgnoreConstructor]
    protected StalkerMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public StalkerMetadata(Optional<NitroxId> friendId, double friendshipEndTime, float infectedAmount, float enzymeEndTime = NO_ENZYME, bool hasLeash = false,
                           Nitrox.Model.DataStructures.Unity.NitroxVector3 leashPosition = default, bool hasSize = false, float size = 0f, float health = UNKNOWN_HEALTH,
                           float tempDamage = 0f)
        : base(infectedAmount, enzymeEndTime, hasLeash, leashPosition, hasSize, size, health, tempDamage)
    {
        FriendId = friendId;
        FriendshipEndTime = friendshipEndTime;
    }

    public override string ToString()
    {
        return $"[{nameof(StalkerMetadata)} FriendId: {FriendId}, FriendshipEndTime: {FriendshipEndTime}, {base.ToString()}]";
    }
}

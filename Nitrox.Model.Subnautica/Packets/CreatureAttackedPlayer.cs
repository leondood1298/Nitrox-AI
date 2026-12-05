using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A creature's hit on a remote player's body, which takes no damage on the simulating client, passed on to that player
[Serializable]
public class CreatureAttackedPlayer : Packet
{
    public NitroxId CreatureId { get; }

    public SessionId TargetSessionId { get; }

    // Before DamageSystem.CalculateDamage, so the attacked player's own suit and game mode apply
    public float OriginalDamage { get; }

    public DamageType Type { get; }

    public CreatureAttackedPlayer(NitroxId creatureId, SessionId targetSessionId, float originalDamage, DamageType type)
    {
        CreatureId = creatureId;
        TargetSessionId = targetSessionId;
        OriginalDamage = originalDamage;
        Type = type;
    }
}

using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Health of a creature, sent by its simulating player whenever it changes so that the next simulating player continues from it.
///     Never 0: deaths are replicated by RemoveCreatureCorpse or EntityDestroyed.
/// </summary>
[Serializable]
public class CreatureHealthChanged : Packet
{
    public NitroxId CreatureId { get; }

    public float Health { get; }

    /// <summary>
    ///     LiveMixin.tempDamage, which every copy gives back at the same rate (LiveMixin.HealTempDamage) without further reports.
    /// </summary>
    public float TempDamage { get; }

    public CreatureHealthChanged(NitroxId creatureId, float health, float tempDamage)
    {
        CreatureId = creatureId;
        Health = health;
        TempDamage = tempDamage;
    }
}

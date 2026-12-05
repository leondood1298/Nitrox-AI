using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     A creature has one metadata slot, so every creature metadata carries its infection; the server merges updates into the stored one.
/// </summary>
[Serializable, DataContract]
[ProtoInclude(50, typeof(WaterParkCreatureMetadata))]
[ProtoInclude(51, typeof(SeaTreaderMetadata))]
[ProtoInclude(52, typeof(StayAtLeashPositionMetadata))]
[ProtoInclude(53, typeof(CreatureInfectionMetadata))]
[ProtoInclude(54, typeof(SeaEmperorBabyMetadata))]
[ProtoInclude(55, typeof(SandSharkMetadata))]
[ProtoInclude(56, typeof(StalkerMetadata))]
[ProtoInclude(57, typeof(CuteFishMetadata))]
[ProtoInclude(58, typeof(WarpedInCreatureMetadata))]
[ProtoInclude(59, typeof(LavaLarvaMetadata))]
public abstract class CreatureMetadata : EntityMetadata
{
    // Not decided yet: the simulating client rolls it from the creature's id
    public const float UNDECIDED = -1f;

    // InfectedMixin.infectedAmount (0 to 1)
    [DataMember(Order = 1)]
    public float InfectedAmount { get; set; }

    public const float NO_ENZYME = 0f;

    // A hero peeper in the prison's aquarium keeps its enzyme (Peeper.Update)
    public const float LASTING_ENZYME = float.MaxValue;

    // DayNightCycle.timePassed at which a hero peeper's enzyme runs out; a later time always wins
    [DataMember(Order = 2)]
    public float EnzymeEndTime { get; set; }

    [DataMember(Order = 3)]
    public bool HasLeash { get; set; }

    // Creature.leashPosition, the place the creature returns to; otherwise each load takes its current place
    [DataMember(Order = 4)]
    public NitroxVector3 LeashPosition { get; set; }

    [DataMember(Order = 5)]
    public bool HasSize { get; set; }

    // Creature.Size (0 to 1), rolled by Creature.Start on each client otherwise
    [DataMember(Order = 6)]
    public float Size { get; set; }

    public const float UNKNOWN_HEALTH = 0f;

    // LiveMixin.health as last reported by the simulating client; only the server writes it
    [DataMember(Order = 7)]
    public float Health { get; set; }

    [DataMember(Order = 8)]
    public float TempDamage { get; set; }

    [IgnoreConstructor]
    protected CreatureMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    // BinaryPack needs a parameter for every member, hence these in every creature metadata's constructor
    protected CreatureMetadata(float infectedAmount, float enzymeEndTime = NO_ENZYME, bool hasLeash = false, NitroxVector3 leashPosition = default, bool hasSize = false,
                               float size = 0f, float health = UNKNOWN_HEALTH, float tempDamage = 0f)
    {
        InfectedAmount = infectedAmount;
        EnzymeEndTime = enzymeEndTime;
        HasLeash = hasLeash;
        LeashPosition = leashPosition;
        HasSize = hasSize;
        Size = size;
        Health = health;
        TempDamage = tempDamage;
    }

    public static bool IsKnownHealth(float health)
    {
        return health > 0f;
    }

    public static bool IsDecided(float infectedAmount)
    {
        return infectedAmount >= 0f;
    }

    public CreatureMetadata WithLeash(NitroxVector3 leashPosition)
    {
        HasLeash = true;
        LeashPosition = leashPosition;
        return this;
    }

    public CreatureMetadata WithSize(float size)
    {
        HasSize = true;
        Size = size;
        return this;
    }

    /// <summary>
    ///     The size is decided once, by the first client to simulate the creature; a later client's own roll must not change it.
    /// </summary>
    public void TakeDecidedFrom(CreatureInfectionMetadata update)
    {
        if (IsDecided(update.InfectedAmount))
        {
            InfectedAmount = update.InfectedAmount;
        }
        EnzymeEndTime = Math.Max(EnzymeEndTime, update.EnzymeEndTime);
        if (update.HasLeash)
        {
            WithLeash(update.LeashPosition);
        }
        if (update.HasSize && !HasSize)
        {
            WithSize(update.Size);
        }
    }

    public void KeepKnownBodyFrom(CreatureMetadata stored)
    {
        if (!HasLeash && stored.HasLeash)
        {
            WithLeash(stored.LeashPosition);
        }
        if (!HasSize && stored.HasSize)
        {
            WithSize(stored.Size);
        }
    }

    // A client's update must not change the health the server holds
    public void KeepHealthFrom(CreatureMetadata? stored)
    {
        Health = stored?.Health ?? UNKNOWN_HEALTH;
        TempDamage = stored?.TempDamage ?? 0f;
    }

    public override string ToString()
    {
        string health = IsKnownHealth(Health) ? $"{Health} (temp {TempDamage})" : "unknown";
        return $"InfectedAmount: {InfectedAmount}, EnzymeEndTime: {EnzymeEndTime}, Leash: {(HasLeash ? LeashPosition.ToString() : "unknown")}, Size: {(HasSize ? Size.ToString() : "unknown")}, Health: {health}";
    }
}

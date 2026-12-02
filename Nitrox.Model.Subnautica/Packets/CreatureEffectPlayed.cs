using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Something a creature of the sender's game did beyond moving and biting, which the other games play on their copy:
///     a Gasopod releasing its pods, a Crabsquid's EMP blast, a Mesmer starting or ending its hypnosis of a player, a Bleeder
///     latching onto a player, a Crashfish attacking, swelling up and exploding. Only the creature's simulating player
///     sends it.
/// </summary>
[Serializable]
public class CreatureEffectPlayed : Packet
{
    public NitroxId CreatureId { get; }

    public CreatureEffect Effect { get; }

    /// <summary>
    ///     Seeds the game's random numbers while the effect plays, so that every game makes the same pods.
    /// </summary>
    public int Seed { get; }

    /// <summary>
    ///     The player the effect is on, for a hypnosis.
    /// </summary>
    public Optional<NitroxId> TargetId { get; }

    public CreatureEffectPlayed(NitroxId creatureId, CreatureEffect effect, int seed, Optional<NitroxId> targetId)
    {
        CreatureId = creatureId;
        Effect = effect;
        Seed = seed;
        TargetId = targetId;
    }

    public enum CreatureEffect
    {
        GAS_PODS_RELEASED,
        EMP_BLAST_CAST,
        HYPNOSIS_STARTED,
        HYPNOSIS_ENDED,

        /// <summary>
        ///     A Bleeder touched the player <see cref="TargetId" />, who takes it on their arm.
        /// </summary>
        BLEEDER_ATTACHED,

        /// <summary>
        ///     A Crashfish darted out of its home to attack (Crash.AttackLastTarget): angry, lunging, its attack sound.
        /// </summary>
        CRASH_ATTACKING,

        /// <summary>
        ///     A Crashfish started to swell up (Crash.Inflate), to explode 2.5 s later.
        /// </summary>
        CRASH_INFLATING,

        /// <summary>
        ///     A Crashfish exploded (Crash.Detonate). Each game shows the explosion and hurts its own player with it.
        /// </summary>
        CRASH_DETONATED
    }
}

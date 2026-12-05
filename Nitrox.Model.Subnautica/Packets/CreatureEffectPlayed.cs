using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A creature effect beyond moving and biting, sent by the simulating client for the others to play on their copy
[Serializable]
public class CreatureEffectPlayed : Packet
{
    public NitroxId CreatureId { get; }

    public CreatureEffect Effect { get; }

    // Seeds the game's random numbers while the effect plays, so every client makes the same pods
    public int Seed { get; }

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

        BLEEDER_ATTACHED,

        // Crash.AttackLastTarget
        CRASH_ATTACKING,

        // Crash.Inflate
        CRASH_INFLATING,

        // Crash.Detonate; each client hurts its own local player with it
        CRASH_DETONATED
    }
}

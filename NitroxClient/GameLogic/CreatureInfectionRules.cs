using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace NitroxClient.GameLogic;

public static class CreatureInfectionRules
{
    // Creature.ProcessInfection infects below 0.05
    public const float NEVER_INFECTS = 1f;

    // Smaller changes come from InfectedMixin.Heal, which a hero peeper calls every physics frame
    public const float IMMEDIATE_SEND_STEP = 0.1f;

    /// <summary>
    ///     Stands in for Random.value in Creature.ProcessInfection, fixed per creature so every client gets the same answer.
    /// </summary>
    public static float Roll(NitroxId creatureId)
    {
        return Roll(creatureId, INFECTION_SEED);
    }

    // Stands in for Random.value in Peeper.InitializeOnce, independent of Roll
    public static float BornHeroRoll(NitroxId peeperId)
    {
        return Roll(peeperId, BORN_HERO_SEED);
    }

    public const float BORN_HERO_CHANCE = 0.05f;

    // The game recharges a born hero's enzyme on load once Peeper.rechargeInterval passed; here when its simulating client gets it
    public static bool MayBornHeroRecharge(float enzymeEndTime, float now, float rechargeInterval)
    {
        if (enzymeEndTime >= CreatureMetadata.LASTING_ENZYME)
        {
            return false;
        }
        return enzymeEndTime <= CreatureMetadata.NO_ENZYME || now >= enzymeEndTime + rechargeInterval;
    }

    // A peeper in the prison's aquarium never loses its enzyme
    public static float GetEnzymeEndTime(float now, float enzymeAmount, bool inPrisonAquarium)
    {
        if (enzymeAmount <= 0f)
        {
            return CreatureMetadata.NO_ENZYME;
        }
        return inPrisonAquarium ? CreatureMetadata.LASTING_ENZYME : now + enzymeAmount;
    }

    public static float GetEnzymeLeft(float enzymeEndTime, float now, float enzymeDuration)
    {
        if (enzymeEndTime >= CreatureMetadata.LASTING_ENZYME)
        {
            return enzymeDuration;
        }
        return Math.Max(0f, Math.Min(enzymeDuration, enzymeEndTime - now));
    }

    public static bool HasDecidedState(float infectedAmount, float enzymeEndTime)
    {
        return CreatureMetadata.IsDecided(infectedAmount) || enzymeEndTime > CreatureMetadata.NO_ENZYME;
    }

    // FNV-1a's offset basis, and another one for an independent roll
    private const uint INFECTION_SEED = 2166136261;
    private const uint BORN_HERO_SEED = 0x9e3779b9;

    private static float Roll(NitroxId creatureId, uint seed)
    {
        // GetHashCode is not guaranteed to be the same across runtimes and processes
        byte[] bytes = new Guid(creatureId.ToString()).ToByteArray();
        unchecked
        {
            uint hash = seed;
            foreach (byte b in bytes)
            {
                hash = (hash ^ b) * 16777619;
            }
            // FNV-1a mixes its low bits poorly: MurmurHash3's finalizer spreads them over the whole value
            hash ^= hash >> 16;
            hash *= 0x85ebca6b;
            hash ^= hash >> 13;
            hash *= 0xc2b2ae35;
            hash ^= hash >> 16;
            return (hash >> 8) / 16777216f;
        }
    }

    public static bool MayWrite(bool simulatesCreature, bool applyingReceivedValue)
    {
        return simulatesCreature || applyingReceivedValue;
    }

    public static bool IsImmediateChange(float previous, float current)
    {
        return current <= 0f || current >= 1f || Math.Abs(current - previous) >= IMMEDIATE_SEND_STEP;
    }
}

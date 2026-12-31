using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.Helpers;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Only the simulating client changes a creature's infection (InfectedMixin.SetInfectedAmount) and a peeper's hero enzyme;
///     the other clients apply what they receive. Undecided rolls are fixed per creature id, so a healthy creature needs nothing stored.
/// </summary>
public class CreatureInfections
{
    // Smaller changes come from InfectedMixin.Heal, which a hero peeper calls every physics frame
    private const float IMMEDIATE_SEND_STEP = 0.1f;

    private readonly SimulationOwnership simulationOwnership;
    private readonly Entities entities;
    private readonly ThrottledPacketSender throttledPacketSender;

    // Never rolled again
    private readonly HashSet<NitroxId> decidedIds = [];

    private readonly Dictionary<NitroxId, float> enzymeEndTimes = [];

    private bool applyingReceivedValue;
    private bool applyingReceivedEnzyme;

    public CreatureInfections(SimulationOwnership simulationOwnership, Entities entities, ThrottledPacketSender throttledPacketSender)
    {
        this.simulationOwnership = simulationOwnership;
        this.entities = entities;
        this.throttledPacketSender = throttledPacketSender;
    }

    public bool MayWrite(InfectedMixin infectedMixin)
    {
        if (!TryGetSyncedCreatureId(infectedMixin, out NitroxId creatureId))
        {
            return true;
        }
        return applyingReceivedValue || simulationOwnership.HasAnyLockType(creatureId);
    }

    public void OnChanged(InfectedMixin infectedMixin, float previousAmount)
    {
        if (applyingReceivedValue || !TryGetSyncedCreatureId(infectedMixin, out NitroxId creatureId) || !simulationOwnership.HasAnyLockType(creatureId))
        {
            return;
        }

        decidedIds.Add(creatureId);
        float amount = infectedMixin.GetInfectedAmount();
        CreatureInfectionMetadata metadata = new(amount, GetEnzymeEndTime(creatureId));
        if (amount <= 0f || amount >= 1f || Mathf.Abs(amount - previousAmount) >= IMMEDIATE_SEND_STEP)
        {
            // A pending throttled value would come after this one and undo it; a leash or size it carried is kept
            entities.BroadcastMetadataUpdateNow(creatureId, metadata);
        }
        else
        {
            entities.BroadcastMetadataUpdateThrottled(creatureId, metadata);
        }
    }

    // Stands in for Random.value in Creature.ProcessInfection
    public float GetInfectionRoll(Creature creature)
    {
        if (!creature.TryGetNitroxId(out NitroxId creatureId))
        {
            return Random.value;
        }
        if (!simulationOwnership.HasAnyLockType(creatureId) || decidedIds.Contains(creatureId))
        {
            return CreatureInfectionRules.NEVER_INFECTS;
        }
        return CreatureInfectionRules.Roll(creatureId);
    }

    // Creature.InitializeOnce rolls it when the creature appears, which can be before we know we simulate it
    public void RollIfUndecided(Creature creature)
    {
        if (!creature.TryGetNitroxId(out NitroxId creatureId) || !simulationOwnership.HasAnyLockType(creatureId))
        {
            return;
        }
        // A corpse keeps the infection it had (its metadata is its decay)
        LiveMixin liveMixin = creature.GetComponent<LiveMixin>();
        if (liveMixin && !liveMixin.IsAlive())
        {
            return;
        }
        if (!decidedIds.Contains(creatureId))
        {
            creature.ProcessInfection();
        }
        if (creature is Peeper peeper)
        {
            RollBornHero(peeper);
        }
    }

    // Stands in for Random.value in Peeper.InitializeOnce
    public float GetBornHeroRoll(Peeper peeper)
    {
        if (!peeper.TryGetNitroxId(out NitroxId peeperId))
        {
            return Random.value;
        }
        if (!simulationOwnership.HasAnyLockType(peeperId) ||
            !CreatureInfectionRules.MayBornHeroRecharge(GetEnzymeEndTime(peeperId), DayNightCycle.main.timePassedAsFloat, peeper.rechargeInterval))
        {
            return CreatureInfectionRules.NEVER_INFECTS;
        }
        return CreatureInfectionRules.BornHeroRoll(peeperId);
    }

    public bool MayBecomeHero(Peeper peeper)
    {
        if (!peeper.TryGetNitroxId(out NitroxId peeperId))
        {
            return true;
        }
        return applyingReceivedEnzyme || simulationOwnership.HasAnyLockType(peeperId);
    }

    public void OnBecameHero(Peeper peeper)
    {
        if (applyingReceivedEnzyme || !peeper.TryGetNitroxId(out NitroxId peeperId) || !simulationOwnership.HasAnyLockType(peeperId))
        {
            return;
        }

        float enzymeEndTime = CreatureInfectionRules.GetEnzymeEndTime(DayNightCycle.main.timePassedAsFloat, peeper.enzymeAmount, peeper._inPrisonAquarium);
        enzymeEndTimes[peeperId] = enzymeEndTime;
        // Carries the infection as it is now (BecomeHero cures it), so a pending throttled value is outdated
        entities.BroadcastMetadataUpdateNow(peeperId, new CreatureInfectionMetadata(GetDecidedAmount(peeper), enzymeEndTime));
    }

    public void ApplyReceived(GameObject gameObject, CreatureMetadata metadata)
    {
        ApplyReceived(gameObject, metadata.InfectedAmount);
        ApplyReceivedEnzyme(gameObject, metadata.EnzymeEndTime);
    }

    /// <summary>
    ///     For a creature without other creature metadata: a fish picked up, dropped or moved is sent as a new entity, and would fall back to its roll.
    /// </summary>
    public CreatureInfectionMetadata? GetDecidedState(InfectedMixin infectedMixin)
    {
        // Sea Treaders, Stalkers and Sand Sharks have metadata of their own, which carries the infection
        if (infectedMixin.player || !infectedMixin.TryGetComponent(out Creature creature) || creature is SeaTreader or Stalker or SandShark)
        {
            return null;
        }
        // A contained fish carries its state in its growth (WaterParkCreatureMetadata), a corpse has only its decay
        if (creature.TryGetComponent(out WaterParkCreature waterParkCreature) && waterParkCreature.age != -1)
        {
            return null;
        }
        if (creature.TryGetComponent(out LiveMixin liveMixin) && !liveMixin.IsAlive())
        {
            return null;
        }

        float infectedAmount = GetDecidedAmount(creature);
        float enzymeEndTime = GetDecidedEnzymeEndTime(creature);
        if (!CreatureMetadata.IsDecided(infectedAmount) && enzymeEndTime <= CreatureMetadata.NO_ENZYME)
        {
            return null;
        }
        return new CreatureInfectionMetadata(infectedAmount, enzymeEndTime);
    }

    public float GetDecidedEnzymeEndTime(Component creatureComponent)
    {
        return creatureComponent.TryGetNitroxId(out NitroxId creatureId) ? GetEnzymeEndTime(creatureId) : CreatureMetadata.NO_ENZYME;
    }

    private void ApplyReceivedEnzyme(GameObject gameObject, float enzymeEndTime)
    {
        if (enzymeEndTime <= CreatureMetadata.NO_ENZYME || !gameObject.TryGetNitroxId(out NitroxId peeperId))
        {
            return;
        }
        // A later time always wins (see CreatureMetadata.EnzymeEndTime)
        enzymeEndTime = Mathf.Max(enzymeEndTime, GetEnzymeEndTime(peeperId));
        enzymeEndTimes[peeperId] = enzymeEndTime;

        if (!gameObject.TryGetComponent(out Peeper peeper))
        {
            return;
        }
        float enzymeLeft = CreatureInfectionRules.GetEnzymeLeft(enzymeEndTime, DayNightCycle.main.timePassedAsFloat, peeper.enzymeDuration);
        if (enzymeLeft <= 0f)
        {
            return;
        }

        applyingReceivedEnzyme = true;
        try
        {
            // Glow and healing trigger; its cure comes with its infection
            peeper.BecomeHero();
            peeper.enzymeAmount = enzymeLeft;
        }
        finally
        {
            applyingReceivedEnzyme = false;
        }
    }

    // Peeper.InitializeOnce can run before we know that we simulate the peeper
    private void RollBornHero(Peeper peeper)
    {
        LargeWorld largeWorld = LargeWorld.main;
        if (!largeWorld || string.Equals("safeShallows", largeWorld.GetBiome(peeper.transform.position), System.StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        if (GetBornHeroRoll(peeper) < CreatureInfectionRules.BORN_HERO_CHANCE)
        {
            peeper.timeRechargeEnzyme = 1f;
            peeper.BecomeHero();
        }
    }

    private float GetEnzymeEndTime(NitroxId creatureId)
    {
        return enzymeEndTimes.TryGetValue(creatureId, out float enzymeEndTime) ? enzymeEndTime : CreatureMetadata.NO_ENZYME;
    }

    public void RollIfUndecided(NitroxId entityId)
    {
        if (NitroxEntity.TryGetComponentFrom(entityId, out Creature creature))
        {
            RollIfUndecided(creature);
        }
    }

    public void ApplyReceived(GameObject gameObject, float infectedAmount)
    {
        if (!CreatureMetadata.IsDecided(infectedAmount))
        {
            return;
        }
        if (gameObject.TryGetNitroxId(out NitroxId creatureId))
        {
            decidedIds.Add(creatureId);
        }
        if (!gameObject.TryGetComponent(out InfectedMixin infectedMixin))
        {
            return;
        }

        applyingReceivedValue = true;
        try
        {
            infectedMixin.SetInfectedAmount(infectedAmount);
        }
        finally
        {
            applyingReceivedValue = false;
        }
    }

    // UNDECIDED lets the server keep or later get the decided value
    public float GetDecidedAmount(Component creatureComponent)
    {
        if (creatureComponent.TryGetNitroxId(out NitroxId creatureId) && decidedIds.Contains(creatureId) &&
            creatureComponent.TryGetComponent(out InfectedMixin infectedMixin))
        {
            return infectedMixin.GetInfectedAmount();
        }
        return CreatureMetadata.UNDECIDED;
    }

    // Players, remote players' cosmetic mixin and the Aquarium's display copies have no Creature
    private static bool TryGetSyncedCreatureId(InfectedMixin infectedMixin, [NotNullWhen(true)] out NitroxId? creatureId)
    {
        creatureId = null;
        return !infectedMixin.player && infectedMixin.GetComponent<Creature>() && infectedMixin.TryGetNitroxId(out creatureId);
    }
}

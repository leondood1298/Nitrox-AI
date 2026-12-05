using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Syncs a creature's leash (Creature.leashPosition) and size through its <see cref="CreatureMetadata" />. Only the simulating client sends.
///     A leash received before Creature.Start is applied after it, as InitializeOnce would otherwise reset it.
/// </summary>
public sealed class CreatureLeashes(SimulationOwnership simulationOwnership, Entities entities)
{
    // Some creatures move their leash all the time (a Skyray, a Cuddlefish following a player)
    public const float LEASH_RESEND_DISTANCE = 2f;

    private const float LEASH_THROTTLE_SECONDS = 2f;

    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly Entities entities = entities;

    private readonly Dictionary<NitroxId, Vector3> knownLeashById = [];
    private readonly Dictionary<NitroxId, Vector3> pendingLeashById = [];
    private readonly HashSet<NitroxId> knownSizeIds = [];

    public static bool LeashMovedEnough(float distance) => distance >= LEASH_RESEND_DISTANCE;

    /// <summary>
    ///     A creature that grows (GrowMixin) or is in an alien containment (scaled by its age) keeps its own size.
    /// </summary>
    public static bool TakesSharedSize(bool grows, bool insideWaterPark) => !grows && !insideWaterPark;

    public void ApplyReceived(GameObject gameObject, CreatureMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out Creature creature) || !gameObject.TryGetNitroxId(out NitroxId creatureId) || creature is SeaTreader)
        {
            return;
        }
        WaterParkCreature waterParkCreature = creature.GetComponent<WaterParkCreature>();
        if (metadata.HasSize && TakesSharedSize(creature.GetComponent<GrowMixin>(), waterParkCreature && waterParkCreature.IsInsideWaterPark()))
        {
            knownSizeIds.Add(creatureId);
            // Before Creature.Start this also keeps it from rolling a size of its own
            creature.SetSize(metadata.Size);
        }
        if (metadata.HasLeash)
        {
            Vector3 leash = metadata.LeashPosition.ToUnity();
            knownLeashById[creatureId] = leash;
            if (creature.isInitialized)
            {
                creature.leashPosition = leash;
            }
            else
            {
                pendingLeashById[creatureId] = leash;
            }
        }
    }

    // Called after Creature.Start, and when we start simulating a creature
    public void OnStarted(Creature creature)
    {
        if (!creature || !creature.TryGetNitroxId(out NitroxId creatureId) || creature is SeaTreader)
        {
            return;
        }
        if (pendingLeashById.TryGetValue(creatureId, out Vector3 pendingLeash))
        {
            pendingLeashById.Remove(creatureId);
            creature.leashPosition = pendingLeash;
        }
        if (!simulationOwnership.HasAnyLockType(creatureId) || IsDeadOrContained(creature))
        {
            return;
        }

        bool sendLeash = !knownLeashById.ContainsKey(creatureId);
        bool sendSize = !knownSizeIds.Contains(creatureId) && creature.Size >= 0f && !creature.GetComponent<GrowMixin>();
        if (sendLeash || sendSize)
        {
            Send(creature, creatureId, sendLeash, sendSize, false);
        }
    }

    public void OnBehaviourUpdated(Creature creature)
    {
        if (!creature.TryGetNitroxId(out NitroxId creatureId) || creature is SeaTreader || !simulationOwnership.HasAnyLockType(creatureId) ||
            !knownLeashById.TryGetValue(creatureId, out Vector3 knownLeash) || !LeashMovedEnough(Vector3.Distance(knownLeash, creature.leashPosition)) ||
            IsDeadOrContained(creature))
        {
            return;
        }
        Send(creature, creatureId, true, false, true);
    }

    private void Send(Creature creature, NitroxId creatureId, bool leash, bool size, bool throttled)
    {
        // The infection is merged into whatever creature metadata the server has; undecided leaves it as it is
        CreatureMetadata metadata = new CreatureInfectionMetadata(CreatureMetadata.UNDECIDED);
        if (leash)
        {
            knownLeashById[creatureId] = creature.leashPosition;
            metadata.WithLeash(creature.leashPosition.ToDto());
        }
        if (size)
        {
            knownSizeIds.Add(creatureId);
            metadata.WithSize(creature.Size);
        }
        if (throttled)
        {
            entities.BroadcastMetadataUpdateThrottled(creatureId, metadata, LEASH_THROTTLE_SECONDS);
        }
        else
        {
            entities.BroadcastMetadataUpdate(creatureId, metadata);
        }
    }

    private static bool IsDeadOrContained(Creature creature)
    {
        LiveMixin liveMixin = creature.GetComponent<LiveMixin>();
        if (liveMixin && !liveMixin.IsAlive())
        {
            return true;
        }
        return creature.TryGetComponent(out WaterParkCreature waterParkCreature) && waterParkCreature.IsInsideWaterPark();
    }
}

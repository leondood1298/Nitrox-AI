using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.Helpers;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     The cure balls (EnzymeBall) a Sea Emperor baby drops are made by the baby's simulating client and shared as entities.
///     A ball cures a creature only on the client simulating that creature.
/// </summary>
public class EnzymeBalls
{
    private readonly SimulationOwnership simulationOwnership;
    private readonly Items items;
    private readonly IPacketSender packetSender;

    public EnzymeBalls(SimulationOwnership simulationOwnership, Items items, IPacketSender packetSender)
    {
        this.simulationOwnership = simulationOwnership;
        this.items = items;
        this.packetSender = packetSender;
    }

    public bool MaySpawn(DropEnzymes dropEnzymes)
    {
        return !TryGetSyncedBabyId(dropEnzymes, out NitroxId babyId) || simulationOwnership.HasAnyLockType(babyId);
    }

    // The ball can be clicked while the baby still holds it, so it is an entity from the moment it is made
    public void Spawned(DropEnzymes dropEnzymes)
    {
        GameObject ball = dropEnzymes.spawnedCureBall;
        if (!ball || ball.TryGetNitroxId(out _) || !TryGetSyncedBabyId(dropEnzymes, out NitroxId babyId) || !simulationOwnership.HasAnyLockType(babyId))
        {
            return;
        }

        items.Dropped(ball, TechType.EnzymeCureBall);
    }

    public bool MayCure(Collider collider, out bool curesCreature)
    {
        curesCreature = false;
        Creature creature = UWE.Utils.GetComponentInHierarchy<Creature>(collider.gameObject);
        if (!creature)
        {
            return true;
        }
        if (creature.TryGetNitroxId(out NitroxId creatureId) && !simulationOwnership.HasAnyLockType(creatureId))
        {
            // Curing it here would fail and still use up the ball; it touches the creature on the simulating client too
            return false;
        }
        InfectedMixin infectedMixin = UWE.Utils.GetComponentInHierarchy<InfectedMixin>(collider.gameObject);
        curesCreature = infectedMixin && infectedMixin.IsInfected();
        return true;
    }

    public void OnTouched(EnzymeBall ball, bool curedCreature)
    {
        if (curedCreature && ball.TryGetNitroxId(out NitroxId ballId))
        {
            packetSender.Send(new EntityDestroyed(ballId));
        }
    }

    private static bool TryGetSyncedBabyId(DropEnzymes dropEnzymes, out NitroxId babyId)
    {
        babyId = null;
        SeaEmperorBaby baby = dropEnzymes.GetComponentInParent<SeaEmperorBaby>();
        return baby && baby.TryGetNitroxId(out babyId);
    }
}

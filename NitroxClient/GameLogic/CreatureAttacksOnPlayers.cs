using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A creature only attacks on its simulating client, where remote players are bodies that take no damage, so that
///     client reports each hit to the player hit, whose client applies it.
/// </summary>
public sealed class CreatureAttacksOnPlayers(IPacketSender packetSender, SimulationOwnership simulationOwnership, CreatureAttackEffects attackEffects)
{
    private readonly IPacketSender packetSender = packetSender;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly CreatureAttackEffects attackEffects = attackEffects;

    private int reportedAttacksBeingApplied;

    // Crash.Detonate's DamageSystem.RadiusDamage names no dealer, so its hits are put down to this creature
    private GameObject explodingCreature;

    public void BeginExplosion(GameObject creature) => explodingCreature = creature;

    public void EndExplosion() => explodingCreature = null;

    public static bool ShouldReport(bool victimIsRemotePlayer, bool localPlayerSimulatesCreature)
    {
        return victimIsRemotePlayer && localPlayerSimulatesCreature;
    }

    // The simulating client reports the hits, so a remote creature aggressive here would bite a second time
    public static bool ShouldLeaveToSimulatingPlayer(bool victimIsLocalPlayer, bool localPlayerSimulatesCreature, bool movedByAnotherPlayer, bool applyingReportedAttack)
    {
        return victimIsLocalPlayer && !localPlayerSimulatesCreature && movedByAnotherPlayer && !applyingReportedAttack;
    }

    public bool CanBiteRemotePlayer(Creature creature, RemotePlayer remotePlayer)
    {
        if (!creature || !creature.TryGetNitroxId(out NitroxId creatureId))
        {
            return false;
        }
        if (!ShouldReport(true, simulationOwnership.HasAnyLockType(creatureId)))
        {
            return false;
        }

        // In a vehicle the game lets the vehicle take the bite
        return remotePlayer.LiveMixin && remotePlayer.LiveMixin.IsAlive() && remotePlayer.CanBeAttacked() && !remotePlayer.Vehicle;
    }

    public void ReportIfHitOnRemotePlayer(LiveMixin victim, GameObject dealer, float originalDamage, DamageType type)
    {
        if (!dealer)
        {
            dealer = explodingCreature;
        }
        if (!victim.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) || !TryGetCreature(dealer, out Creature creature, out NitroxId creatureId))
        {
            return;
        }

        if (ShouldReport(true, simulationOwnership.HasAnyLockType(creatureId)))
        {
            packetSender.Send(new CreatureAttackedPlayer(creatureId, remotePlayerIdentifier.RemotePlayer.SessionId, originalDamage, type));
        }
    }

    // ShockerMeleeAttack.OnTouch does not name the Ampeel as dealer, so a shock on a remote player is reported here instead
    public bool TryShockRemotePlayer(ShockerMeleeAttack attack, Collider collider) => TryShockRemotePlayer(attack, collider ? attack.GetTarget(collider) : null);

    private bool TryShockRemotePlayer(ShockerMeleeAttack attack, GameObject target)
    {
        Creature creature = attack.creature;
        if (!target || !target.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) || !CanBiteRemotePlayer(creature, remotePlayerIdentifier.RemotePlayer) ||
            !creature.TryGetNitroxId(out NitroxId creatureId))
        {
            return false;
        }
        if (attack.frozen || Time.time < attack.timeLastElectricalDamage + attack.electricalDamageInterval || !attack.liveMixin.IsAlive())
        {
            return true;
        }

        attack.timeLastElectricalDamage = Time.time;
        packetSender.Send(new CreatureAttackedPlayer(creatureId, remotePlayerIdentifier.RemotePlayer.SessionId, attack.electricalDamage, DamageType.Electrical));
        packetSender.Send(new CreatureBitePlayed(creatureId));
        if (attack.electricalAttackSound)
        {
            Utils.PlayEnvSound(attack.electricalAttackSound, target.transform.position, 20f);
        }
        return true;
    }

    public bool IsLeftToSimulatingPlayer(LiveMixin victim, GameObject dealer)
    {
        Player localPlayer = Player.main;
        if (!localPlayer || victim != localPlayer.liveMixin || !TryGetCreature(dealer, out Creature creature, out NitroxId creatureId))
        {
            return false;
        }

        return ShouldLeaveToSimulatingPlayer(true, simulationOwnership.HasAnyLockType(creatureId),
                                             creature.GetComponent<RemotelyControlled>() || simulationOwnership.IsSimulatedByAnotherPlayer(creatureId),
                                             reportedAttacksBeingApplied > 0);
    }

    public void ApplyReported(CreatureAttackedPlayer attack)
    {
        Player localPlayer = Player.main;
        if (!localPlayer || !localPlayer.liveMixin || !localPlayer.liveMixin.IsAlive())
        {
            return;
        }

        // As MeleeAttack.CanDealDamageTo checks. In a vehicle the vehicle takes the bite, which the simulating client cannot tell.
        if (!localPlayer.CanBeAttacked() || localPlayer.GetVehicle())
        {
            return;
        }

        NitroxEntity.TryGetObjectFrom(attack.CreatureId, out GameObject creatureObject);

        reportedAttacksBeingApplied++;
        try
        {
            float extraDamage = attackEffects.ApplyOnLocalPlayer(creatureObject, attack.OriginalDamage, attack.Type);
            // As MeleeAttack.OnTouch; the creature may not be loaded locally
            localPlayer.liveMixin.TakeDamage(attack.OriginalDamage + extraDamage, default, attack.Type, creatureObject);
        }
        finally
        {
            reportedAttacksBeingApplied--;
        }
    }

    private static bool TryGetCreature(GameObject dealer, out Creature creature, out NitroxId creatureId)
    {
        creatureId = null;
        creature = dealer ? dealer.GetComponentInParent<Creature>() : null;
        return creature && creature.TryGetNitroxId(out creatureId);
    }
}

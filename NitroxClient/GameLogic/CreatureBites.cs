using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Bites are decided on the creature's simulating client and sent (<see cref="CreatureBitePlayed" />); remote copies
///     only show them and never bite on their own.
/// </summary>
public sealed class CreatureBites(IPacketSender packetSender, SimulationOwnership simulationOwnership)
{
    // As MeleeAttack.OnTouch gives Utils.PlayEnvSound
    private const float BITE_SOUND_DISTANCE = 20f;

    private readonly IPacketSender packetSender = packetSender;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;

    public static bool MayBiteHere(bool localPlayerSimulatesCreature, bool movedByAnotherPlayer)
    {
        return localPlayerSimulatesCreature || !movedByAnotherPlayer;
    }

    public bool MayBite(Creature creature)
    {
        if (!creature || !creature.TryGetNitroxId(out NitroxId creatureId))
        {
            return true;
        }
        // A creature that stays still sends no position, so its copy may have no RemotelyControlled while another player simulates it
        return MayBiteHere(simulationOwnership.HasAnyLockType(creatureId),
                           creature.GetComponent<RemotelyControlled>() || simulationOwnership.IsSimulatedByAnotherPlayer(creatureId));
    }

    public bool MayBite(MeleeAttack meleeAttack) => MayBite(meleeAttack.creature);

    public void Bit(Creature creature)
    {
        if (creature && creature.TryGetNitroxId(out NitroxId creatureId) && simulationOwnership.HasAnyLockType(creatureId))
        {
            packetSender.Send(new CreatureBitePlayed(creatureId));
        }
    }

    public void Bit(MeleeAttack meleeAttack) => Bit(meleeAttack.creature);

    // What MeleeAttack.OnTouch shows: the biting pose (MeleeAttack.ManagedUpdate, from timeLastBite), the blood and the sound
    public void Apply(CreatureBitePlayed bite)
    {
        if (simulationOwnership.HasAnyLockType(bite.CreatureId) || !NitroxEntity.TryGetComponentFrom(bite.CreatureId, out Creature creature))
        {
            return;
        }
        MeleeAttack meleeAttack = creature.GetComponentInChildren<MeleeAttack>();
        if (!meleeAttack)
        {
            return;
        }
        LiveMixin liveMixin = creature.GetComponent<LiveMixin>();
        if (liveMixin && !liveMixin.IsAlive())
        {
            return;
        }

        meleeAttack.timeLastBite = Time.time;
        Vector3 mouthPosition = meleeAttack.mouth ? meleeAttack.mouth.transform.position : creature.transform.position;
        if (meleeAttack is ShockerMeleeAttack shockerMeleeAttack && shockerMeleeAttack.electricalAttackSound)
        {
            Utils.PlayEnvSound(shockerMeleeAttack.electricalAttackSound, mouthPosition, BITE_SOUND_DISTANCE);
            return;
        }
        if (meleeAttack.damageFX)
        {
            Object.Instantiate(meleeAttack.damageFX, mouthPosition, meleeAttack.damageFX.transform.rotation);
        }
        if (meleeAttack.attackSound)
        {
            Utils.PlayEnvSound(meleeAttack.attackSound, mouthPosition, BITE_SOUND_DISTANCE);
        }
    }
}

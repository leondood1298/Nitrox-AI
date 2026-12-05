using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using static Nitrox.Model.Subnautica.Packets.CreatureEffectPlayed;

namespace NitroxClient.GameLogic;

/// <summary>
///     Lets a Bleeder latch onto a remote player, whose body is a trigger nothing collides with (AttachAndSuck.OnCollisionEnter).
///     The simulating client sees the touch and tells the latched player's client, which takes an exclusive lock and latches it on.
/// </summary>
public sealed class Bleeders(IPacketSender packetSender, SimulationOwnership simulationOwnership, PlayerManager playerManager)
{
    // About where it would collide with the body
    public const float TOUCH_DISTANCE = 1.2f;

    // As in AttachAndSuck.OnCollisionEnter
    private const float REATTACH_DELAY = 4f;

    private readonly IPacketSender packetSender = packetSender;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly PlayerManager playerManager = playerManager;

    public static bool TouchesBody(float distance) => distance <= TOUCH_DISTANCE;

    public bool MayLatchOnHere(AttachAndSuck attachAndSuck)
    {
        return !attachAndSuck.TryGetNitroxId(out NitroxId bleederId) || simulationOwnership.HasAnyLockType(bleederId);
    }

    public void CheckTouchOfOtherPlayers(AttachAndSuck attachAndSuck)
    {
        if (attachAndSuck.active || attachAndSuck.currentTarget || Time.time < attachAndSuck.timeDetached + REATTACH_DELAY ||
            !attachAndSuck.TryGetNitroxId(out NitroxId bleederId) || !simulationOwnership.HasAnyLockType(bleederId))
        {
            return;
        }
        LiveMixin liveMixin = attachAndSuck.GetComponent<LiveMixin>();
        if (!liveMixin || !liveMixin.IsAlive())
        {
            return;
        }

        Vector3 position = attachAndSuck.transform.position;
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            if (!remotePlayer.Body || remotePlayer.Vehicle || !remotePlayer.CanBeAttacked() || !remotePlayer.LiveMixin || !remotePlayer.LiveMixin.IsAlive() ||
                !TouchesBody(Vector3.Distance(remotePlayer.Body.transform.position, position)))
            {
                continue;
            }
            // Not again while that player's client takes it over
            attachAndSuck.timeDetached = Time.time;
            packetSender.Send(new CreatureEffectPlayed(bleederId, CreatureEffect.BLEEDER_ATTACHED, 0, Optional.Of(remotePlayer.PlayerContext.PlayerNitroxId)));
            return;
        }
    }

    public void LatchedOntoLocalPlayer(GameObject bleederObject, NitroxId bleederId)
    {
        Player player = Player.main;
        if (!player || !player.armsController || !player.armsController.bleederAttackTarget || player.armsController.bleederAttackTarget.occupied ||
            !player.CanBeAttacked() || player.IsInSub() || player.GetMode() != Player.Mode.Normal || !bleederObject.TryGetComponent(out AttachAndSuck _))
        {
            return;
        }
        simulationOwnership.RequestSimulationLock(new LockRequest<LatchContext>(bleederId, SimulationLockType.EXCLUSIVE, OnLatchLock, new LatchContext()));
    }

    public void Detached(AttachAndSuck attachAndSuck)
    {
        if (attachAndSuck.TryGetNitroxId(out NitroxId bleederId) && simulationOwnership.HasExclusiveLock(bleederId))
        {
            simulationOwnership.RequestSimulationLock(bleederId, SimulationLockType.TRANSIENT);
        }
    }

    private static void OnLatchLock(NitroxId bleederId, bool acquired, LatchContext context)
    {
        Player player = Player.main;
        if (!acquired || !player || !player.armsController || !NitroxEntity.TryGetComponentFrom(bleederId, out AttachAndSuck attachAndSuck))
        {
            return;
        }
        BleederAttachTarget target = player.armsController.bleederAttackTarget;
        if (!target || target.occupied || attachAndSuck.currentTarget)
        {
            return;
        }

        // What AttachAndSuck.OnCollisionEnter does on touching the player; Creature.UpdateBehaviour then starts sucking
        Transform bleederTransform = attachAndSuck.transform;
        attachAndSuck.currentTarget = target;
        attachAndSuck.targetLiveMixin = player.liveMixin;
        attachAndSuck.attached = false;
        attachAndSuck.startPos = bleederTransform.position;
        attachAndSuck.startRot = bleederTransform.rotation;
        attachAndSuck.timeTargetSet = Time.time;
        target.occupied = true;
        target.attached = false;
        target.bleeder = attachAndSuck.bleeder;
    }

    private sealed class LatchContext : LockRequestContext
    {
    }
}

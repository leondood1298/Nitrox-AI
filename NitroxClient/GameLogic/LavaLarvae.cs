using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Lava Larvae on vehicles. The client simulating the larva attaches it (AttachToVehicle.Perform) and passes the drain to
///     the client simulating the vehicle (<see cref="VehicleEnergyDrained" />). Which vehicle and point it is attached to is
///     its <see cref="LavaLarvaMetadata" />; the other clients take that point on their copy and show its attacking pose.
/// </summary>
public sealed class LavaLarvae
{
    // A larva drains a little energy every frame
    private const float DRAIN_SEND_INTERVAL = 1f;

    private const string ATTACKING_PARAMETER = "attacking";

    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;
    private readonly Dictionary<NitroxId, (float Amount, float FirstDrainTime)> pendingDrains = [];

    private readonly Dictionary<NitroxId, Dictionary<NitroxId, int>> waitingForVehicle = [];

    private bool applyingStoredState;

    public LavaLarvae(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
        simulationOwnership.SimulationChanged += SimulationChanged;
    }

    // False when the drain is passed on to the client simulating the vehicle
    public bool DrainsHere(LavaLarvaTarget target, float amount)
    {
        if (!TryGetVehicleId(target, out NitroxId vehicleId) || simulationOwnership.HasAnyLockType(vehicleId))
        {
            return true;
        }

        float now = Time.time;
        if (!pendingDrains.TryGetValue(vehicleId, out (float Amount, float FirstDrainTime) pending))
        {
            pending = (0f, now);
        }
        pending.Amount += amount;
        if (now - pending.FirstDrainTime >= DRAIN_SEND_INTERVAL)
        {
            packetSender.Send(new VehicleEnergyDrained(vehicleId, pending.Amount));
            pendingDrains.Remove(vehicleId);
        }
        else
        {
            pendingDrains[vehicleId] = pending;
        }
        return false;
    }

    public void ApplyDrain(VehicleEnergyDrained drain)
    {
        if (!NitroxEntity.TryGetObjectFrom(drain.VehicleId, out GameObject vehicleObject) || !simulationOwnership.HasAnyLockType(drain.VehicleId))
        {
            return;
        }
        LavaLarvaTarget target = vehicleObject.GetComponentInChildren<LavaLarvaTarget>(true);
        if (target)
        {
            // The game's own way, which knows a Cyclops from a vehicle; not passed on again since the vehicle is simulated here
            target.ConsumeEnergy(drain.Amount);
        }
    }

    public void Attached(AttachToVehicle attachToVehicle)
    {
        if (applyingStoredState)
        {
            return;
        }
        LavaLarvaTarget target = attachToVehicle.currTarget;
        LavaLarvaAttachPoint point = attachToVehicle.currentAttachPoint;
        if (!target || !point || !attachToVehicle.TryGetNitroxId(out NitroxId larvaId) || !simulationOwnership.HasAnyLockType(larvaId) ||
            !TryGetVehicleId(target, out NitroxId vehicleId))
        {
            return;
        }
        int pointIndex = Array.IndexOf(target.attachPoints, point);
        if (pointIndex < 0)
        {
            return;
        }
        // A point we had shown the larva at before it attached for real somewhere else
        ReleaseOtherPoints(target, point, attachToVehicle.gameObject);
        Send(larvaId, new LavaLarvaMetadata(true, vehicleId, pointIndex, CreatureMetadata.UNDECIDED));
    }

    // Sent by whichever client had the larva attached, also one that just stopped simulating it
    public void Detaching(AttachToVehicle attachToVehicle)
    {
        LavaLarvaAttachPoint point = attachToVehicle.currentAttachPoint;
        if (!applyingStoredState && point && point.attached && attachToVehicle.TryGetNitroxId(out NitroxId larvaId))
        {
            Send(larvaId, new LavaLarvaMetadata(false, null, -1, CreatureMetadata.UNDECIDED));
        }
    }

    // A larva whose simulation went to another client (grabbed by a propulsion cannon, for example) lets go here
    public void ReleaseIfSimulatedElsewhere(AttachToVehicle attachToVehicle)
    {
        if (attachToVehicle.IsAttached() && attachToVehicle.TryGetNitroxId(out NitroxId larvaId) && !simulationOwnership.HasAnyLockType(larvaId))
        {
            attachToVehicle.SetDetached();
        }
    }

    public void ApplyStoredState(GameObject larvaObject, LavaLarvaMetadata state)
    {
        if (!larvaObject.TryGetNitroxId(out NitroxId larvaId))
        {
            return;
        }
        ForgetWaiting(larvaId);
        ReleaseShownPoints(larvaObject);

        if (!state.Attached || state.VehicleId == null)
        {
            ShowPose(larvaObject, false);
            return;
        }
        if (!NitroxEntity.TryGetObjectFrom(state.VehicleId, out GameObject vehicleObject))
        {
            // The vehicle may come later; a larva of a vehicle that is gone for good just waits
            if (!waitingForVehicle.TryGetValue(state.VehicleId, out Dictionary<NitroxId, int> larvae))
            {
                waitingForVehicle[state.VehicleId] = larvae = [];
            }
            larvae[larvaId] = state.AttachPoint;
            return;
        }
        Attach(larvaObject, larvaId, vehicleObject, state.AttachPoint);
    }

    public void VehicleSpawned(NitroxId vehicleId, GameObject vehicleObject)
    {
        if (!waitingForVehicle.TryGetValue(vehicleId, out Dictionary<NitroxId, int> larvae))
        {
            return;
        }
        waitingForVehicle.Remove(vehicleId);
        foreach (KeyValuePair<NitroxId, int> larva in larvae)
        {
            if (NitroxEntity.TryGetObjectFrom(larva.Key, out GameObject larvaObject))
            {
                Attach(larvaObject, larva.Key, vehicleObject, larva.Value);
            }
        }
    }

    private void Attach(GameObject larvaObject, NitroxId larvaId, GameObject vehicleObject, int pointIndex)
    {
        LavaLarvaTarget target = vehicleObject.GetComponentInChildren<LavaLarvaTarget>(true);
        if (!target || target.attachPoints == null || pointIndex < 0 || pointIndex >= target.attachPoints.Length)
        {
            return;
        }
        LavaLarvaAttachPoint point = target.attachPoints[pointIndex];
        point.occupied = true;
        point.attached = true;
        point.lavaLarva = larvaObject;

        AttachToVehicle attachToVehicle = larvaObject.GetComponentInChildren<AttachToVehicle>(true);
        if (attachToVehicle && simulationOwnership.HasAnyLockType(larvaId))
        {
            AttachForReal(attachToVehicle, target, point);
            return;
        }

        ShowPose(larvaObject, true);
        // AttachToVehicle.OnDisable then frees the point when the larva dies or its cell unloads
        if (attachToVehicle)
        {
            attachToVehicle.currentAttachPoint = point;
        }
        // As AttachToVehicle.SetAttached tells a Cyclops (its alarm)
        if (target.IsCyclops() && target.subControl)
        {
            target.subControl.BroadcastMessage("AttachedLavaLarva", larvaObject, SendMessageOptions.DontRequireReceiver);
        }
    }

    /// <summary>
    ///     As AttachToVehicle.Perform leaves the larva at its point, without the attach sound, and as its current action so
    ///     that it goes on draining instead of starting over.
    /// </summary>
    private void AttachForReal(AttachToVehicle attachToVehicle, LavaLarvaTarget target, LavaLarvaAttachPoint point)
    {
        Transform larva = attachToVehicle.transform;
        attachToVehicle.currTarget = target;
        attachToVehicle.currentAttachPoint = point;
        attachToVehicle.startPos = larva.position;
        attachToVehicle.startRot = larva.rotation;
        // The next Update puts it at the point at once
        attachToVehicle.timeTargetSet = Time.time - attachToVehicle.transitionTime;
        attachToVehicle.state = AttachToVehicle.State.Transition;

        FMOD_StudioEventEmitter attachSound = attachToVehicle.attachSound;
        attachToVehicle.attachSound = null;
        applyingStoredState = true;
        try
        {
            using (FMODSystem.SuppressSendingSounds())
            {
                attachToVehicle.SetAttached();
            }
        }
        finally
        {
            applyingStoredState = false;
            attachToVehicle.attachSound = attachSound;
        }
        if (attachToVehicle.creature)
        {
            attachToVehicle.creature.prevBestAction = attachToVehicle;
        }
    }

    private static void ShowPose(GameObject larvaObject, bool attached)
    {
        if (larvaObject.TryGetComponent(out Creature creature))
        {
            SafeAnimator.SetBool(creature.GetAnimator(), ATTACKING_PARAMETER, attached);
        }
    }

    private void ReleaseShownPoints(GameObject larvaObject)
    {
        AttachToVehicle attachToVehicle = larvaObject.GetComponentInChildren<AttachToVehicle>(true);
        if (attachToVehicle && attachToVehicle.IsAttached())
        {
            applyingStoredState = true;
            try
            {
                attachToVehicle.SetDetached();
            }
            finally
            {
                applyingStoredState = false;
            }
        }
        else if (attachToVehicle && attachToVehicle.state == AttachToVehicle.State.None)
        {
            attachToVehicle.currentAttachPoint = null;
        }
        foreach (LavaLarvaAttachPoint point in UnityEngine.Object.FindObjectsOfType<LavaLarvaAttachPoint>())
        {
            if (point.lavaLarva == larvaObject)
            {
                LavaLarvaTarget target = point.GetComponentInParent<LavaLarvaTarget>();
                point.Clear();
                if (target && target.IsCyclops() && target.subControl)
                {
                    target.subControl.BroadcastMessage("DetachedLavaLarva", larvaObject, SendMessageOptions.DontRequireReceiver);
                }
            }
        }
    }

    private static void ReleaseOtherPoints(LavaLarvaTarget target, LavaLarvaAttachPoint keptPoint, GameObject larvaObject)
    {
        foreach (LavaLarvaAttachPoint point in target.attachPoints)
        {
            if (point != keptPoint && point.lavaLarva == larvaObject)
            {
                point.Clear();
            }
        }
    }

    private void ForgetWaiting(NitroxId larvaId)
    {
        foreach (Dictionary<NitroxId, int> larvae in waitingForVehicle.Values)
        {
            larvae.Remove(larvaId);
        }
    }

    // A larva shown at a point whose simulation comes to us stays on, attached for real
    private void SimulationChanged(NitroxId id, bool simulatedHere)
    {
        if (!simulatedHere || !NitroxEntity.TryGetComponentFrom(id, out AttachToVehicle attachToVehicle) || attachToVehicle.state != AttachToVehicle.State.None)
        {
            return;
        }
        LavaLarvaAttachPoint point = attachToVehicle.currentAttachPoint;
        if (!point || !point.attached || point.lavaLarva != attachToVehicle.gameObject)
        {
            return;
        }
        LavaLarvaTarget target = point.GetComponentInParent<LavaLarvaTarget>();
        if (!target)
        {
            return;
        }
        // AttachToVehicle.SetAttached adds the larva's icon to the Cyclops' hologram again: the shown larva's icon goes first
        if (target.IsCyclops() && target.subControl)
        {
            target.subControl.BroadcastMessage("DetachedLavaLarva", attachToVehicle.gameObject, SendMessageOptions.DontRequireReceiver);
        }
        AttachForReal(attachToVehicle, target, point);
    }

    private void Send(NitroxId larvaId, LavaLarvaMetadata state)
    {
        // A larva also comes off while a remote Cyclops update is applied (SubRoot.StartSubShielded hurts it, FleeOnDamage makes it let go)
        using (PacketSuppressor<EntityMetadataUpdate>.Lift())
        {
            packetSender.Send(new EntityMetadataUpdate(larvaId, state));
        }
    }

    private static bool TryGetVehicleId(LavaLarvaTarget target, out NitroxId vehicleId)
    {
        if (target.vehicle)
        {
            return target.vehicle.TryGetNitroxId(out vehicleId);
        }
        if (target.TryGetComponentInParent(out SubRoot subRoot, true))
        {
            return subRoot.TryGetNitroxId(out vehicleId);
        }
        vehicleId = null;
        return false;
    }
}

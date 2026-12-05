using System;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Who controls which Scanner Room camera. A player controls a camera with the exclusive simulation lock on it.
/// </summary>
public class MapRoomCameras
{
    // A click takes the screen's current camera; cycling uses 1 or -1.
    public const int CLICK_DIRECTION = 0;

    private readonly IPacketSender packetSender;
    private readonly IMultiplayerSession multiplayerSession;
    private readonly SimulationOwnership simulationOwnership;
    private readonly ScannerRoomClientDiagnostics diagnostics;

    // While control moves on to the next camera, the first is not given up yet.
    private readonly HashSet<NitroxId> locallyControlled = [];

    private readonly HashSet<NitroxId> pendingControl = [];

    private readonly Dictionary<NitroxId, SessionId> remoteControllers = [];

    private readonly HashSet<int> loggedUnavailableCameras = [];

    // The game method held back until the lock was granted is running; it passes TryStartControl a second time.
    private bool runningGrantedStart;

    public MapRoomCameras(IPacketSender packetSender, IMultiplayerSession multiplayerSession, SimulationOwnership simulationOwnership, ScannerRoomClientDiagnostics diagnostics)
    {
        this.packetSender = packetSender;
        this.multiplayerSession = multiplayerSession;
        this.simulationOwnership = simulationOwnership;
        this.diagnostics = diagnostics;
    }

    public static MapRoomCamera PeekCamera(MapRoomScreen screen, int direction)
    {
        int index = screen.currentIndex;
        screen.currentIndex = screen.NormalizeIndex(index + direction);
        MapRoomCamera camera = screen.FindCamera(direction == CLICK_DIRECTION ? 1 : direction);
        screen.currentIndex = index;
        return camera;
    }

    /// <summary>
    ///     Until the server grants the exclusive lock the player stays where they are; <paramref name="runVanilla" /> runs once it is granted.
    /// </summary>
    public bool TryStartControl(MapRoomScreen screen, int direction, Action runVanilla)
    {
        if (runningGrantedStart)
        {
            return true;
        }
        MapRoomCamera camera = PeekCamera(screen, direction);
        if (!camera || camera == screen.currentCamera || !camera.TryGetNitroxId(out NitroxId cameraId) || simulationOwnership.HasExclusiveLock(cameraId))
        {
            return true;
        }
        if (pendingControl.Add(cameraId))
        {
            // Sent before the lock request so the server knows the lock is for a player's control, not a Stalker carrying the camera.
            packetSender.Send(new MapRoomCameraControlChanged(cameraId, multiplayerSession.Reservation.SessionId, true));
            diagnostics.Record("control_publish", "ok", cameraId, reason: "lock_requested");
            simulationOwnership.RequestSimulationLock(new LockRequest<CameraControlStart>(cameraId, SimulationLockType.EXCLUSIVE, LockAnswered, new CameraControlStart(screen, runVanilla)));
        }
        return false;
    }

    /// <summary>
    ///     The game can choose another camera than the one the lock was asked for, if something changed meanwhile.
    /// </summary>
    public bool MayEnterView(MapRoomCamera camera, MapRoomScreen screen)
    {
        if (camera.TryGetNitroxId(out NitroxId cameraId) && simulationOwnership.HasExclusiveLock(cameraId))
        {
            return true;
        }
        // A screen with a current camera keeps the player's input.
        if (screen && screen.currentCamera == camera)
        {
            screen.currentCamera = null;
        }
        return false;
    }

    public void ControlStarted(MapRoomCamera camera)
    {
        if (!camera.TryGetNitroxId(out NitroxId cameraId) || !locallyControlled.Add(cameraId))
        {
            return;
        }
        remoteControllers.Remove(cameraId);
        // Not announced yet if we held the lock already (our Stalker carries the camera).
        if (!pendingControl.Remove(cameraId))
        {
            packetSender.Send(new MapRoomCameraControlChanged(cameraId, multiplayerSession.Reservation.SessionId, true));
        }
        MovementBroadcaster.RegisterWatched(camera.gameObject, cameraId);
        diagnostics.Record("control_publish", "ok", cameraId, reason: "control_taken");
    }

    /// <summary>
    ///     Control is given up before the lock, so nobody sees an exclusive lock that stands for nothing.
    /// </summary>
    public void ControlEnded(MapRoomCamera camera)
    {
        if (!camera || !camera.TryGetNitroxId(out NitroxId cameraId) || !locallyControlled.Remove(cameraId))
        {
            return;
        }
        MovementBroadcaster.UnregisterWatched(cameraId);
        packetSender.Send(new MapRoomCameraControlChanged(cameraId, multiplayerSession.Reservation.SessionId, false));
        if (simulationOwnership.HasExclusiveLock(cameraId))
        {
            // Set at once so retaking the camera before the answer asks for the exclusive lock again.
            simulationOwnership.SimulateEntity(cameraId, SimulationLockType.TRANSIENT);
            simulationOwnership.RequestSimulationLock(cameraId, SimulationLockType.TRANSIENT);
        }
        diagnostics.Record("control_publish", "ok", cameraId, reason: "control_given_up");
    }

    public void LockLost(NitroxId cameraId) => EndLocalControl(cameraId, "lock_lost");

    private void LockAnswered(NitroxId cameraId, bool acquired, CameraControlStart start)
    {
        if (!acquired)
        {
            pendingControl.Remove(cameraId);
            // Another player took the camera before we heard of it.
            diagnostics.Record("control_apply", "reject", cameraId, reason: "lock_denied");
            if (Language.main)
            {
                ErrorMessage.AddMessage(Language.main.Get("Nitrox_DenyOwnershipHand"));
            }
            return;
        }
        if (start.Screen)
        {
            runningGrantedStart = true;
            try
            {
                start.RunVanilla();
            }
            finally
            {
                runningGrantedStart = false;
            }
        }
        if (pendingControl.Remove(cameraId))
        {
            // The game did not take the camera after all, but the server has us as its controller since it granted the lock.
            diagnostics.Record("control_apply", "reject", cameraId, reason: "not_taken");
            packetSender.Send(new MapRoomCameraControlChanged(cameraId, multiplayerSession.Reservation.SessionId, false));
            simulationOwnership.SimulateEntity(cameraId, SimulationLockType.TRANSIENT);
            simulationOwnership.RequestSimulationLock(cameraId, SimulationLockType.TRANSIENT);
        }
    }

    // Does not tell the server, which knows already.
    private void EndLocalControl(NitroxId cameraId, string reason)
    {
        if (!locallyControlled.Remove(cameraId))
        {
            return;
        }
        MovementBroadcaster.UnregisterWatched(cameraId);
        diagnostics.Record("control_apply", "reject", cameraId, reason: reason);
        if (NitroxEntity.TryGetComponentFrom(cameraId, out MapRoomCamera camera))
        {
            // The game always pairs FreeCamera (drone sounds, screen effect) with ExitLockedMode (player position, view).
            camera.FreeCamera(resetPlayerPosition: true);
            camera.ExitLockedMode(resetPlayerPosition: true);
        }
    }

    public void ProcessControlChanged(MapRoomCameraControlChanged packet)
    {
        bool isLocalPlayer = packet.SessionId == multiplayerSession.Reservation.SessionId;
        if (packet.IsControlling)
        {
            if (isLocalPlayer)
            {
                return;
            }
            remoteControllers[packet.CameraId] = packet.SessionId;
            // If we thought we controlled it, we lost the lock on the way.
            EndLocalControl(packet.CameraId, $"taken_by_{packet.SessionId}");
            EnsureMovedByItsController(packet.CameraId);
            diagnostics.Record("control_apply", "ok", packet.CameraId, reason: $"remote_pilot_{packet.SessionId}");
            return;
        }
        if (isLocalPlayer)
        {
            // The server refused our control or the camera is gone.
            EndLocalControl(packet.CameraId, "ended_by_server");
            return;
        }
        // The next player's control can arrive before the previous one's release.
        if (!remoteControllers.TryGetValue(packet.CameraId, out SessionId controller) || controller != packet.SessionId)
        {
            diagnostics.Record("control_release_apply", "stale", packet.CameraId, reason: $"remote_pilot_{packet.SessionId}");
            return;
        }
        remoteControllers.Remove(packet.CameraId);
        StopBeingMovedByAController(packet.CameraId);
        diagnostics.Record("control_release_apply", "ok", packet.CameraId, reason: $"remote_pilot_{packet.SessionId}");
    }

    private static void EnsureMovedByItsController(NitroxId cameraId)
    {
        if (NitroxEntity.TryGetObjectFrom(cameraId, out GameObject cameraObject) && cameraObject.GetComponent<MapRoomCamera>() &&
            !cameraObject.GetComponent<MapRoomCameraMovementReplicator>())
        {
            cameraObject.AddComponent<MapRoomCameraMovementReplicator>();
        }
    }

    private static void StopBeingMovedByAController(NitroxId cameraId)
    {
        if (NitroxEntity.TryGetObjectFrom(cameraId, out GameObject cameraObject) && cameraObject.TryGetComponent(out MapRoomCameraMovementReplicator replicator))
        {
            UnityEngine.Object.Destroy(replicator);
            MapRoomCameraDocks.SettleInDock(cameraObject);
        }
    }

    public bool CanBeControlled(MapRoomCamera camera, bool gameOffers)
    {
        bool controllerStateAllows = CanSelectForControl(camera);
        bool offered = gameOffers && controllerStateAllows;
        int instanceId = camera.GetInstanceID();
        if (offered)
        {
            loggedUnavailableCameras.Remove(instanceId);
        }
        else if (loggedUnavailableCameras.Add(instanceId))
        {
            float energy = camera.energyMixin ? camera.energyMixin.charge : -1f;
            bool alive = camera.liveMixin && camera.liveMixin.IsAlive();
            bool attached = camera.pickupAble && camera.pickupAble.attached;
            Log.Warn($"[MapRoomCamera] Camera {camera.cameraNumber} unavailable: vanilla={gameOffers}, controllerState={controllerStateAllows}, energy={energy:F2}, alive={alive}, attached={attached}, activeAndEnabled={camera.isActiveAndEnabled}");
        }
        return offered;
    }

    internal bool CanSelectForControl(MapRoomCamera camera) => !camera || !camera.TryGetNitroxId(out NitroxId cameraId) || CanSelectForControl(cameraId);

    internal bool CanSelectForControl(NitroxId cameraId) => !remoteControllers.ContainsKey(cameraId);

    /// <summary>
    ///     Whether this player controls the camera or has asked for it.
    /// </summary>
    public bool HasPendingControl(NitroxId cameraId) => pendingControl.Contains(cameraId);

    public bool HasLocalControl(NitroxId cameraId) => locallyControlled.Contains(cameraId);

    // Nobody simulating a camera any more means it is gone with its room.
    internal void ClearControlState(NitroxId cameraId)
    {
        pendingControl.Remove(cameraId);
        bool wasControlled = remoteControllers.Remove(cameraId) | locallyControlled.Contains(cameraId);
        EndLocalControl(cameraId, "ownership_dropped");
        StopBeingMovedByAController(cameraId);
        if (wasControlled)
        {
            diagnostics.Record("ownership_clear", "ok", cameraId, reason: "canonical_drop");
        }
    }

    // A joining player learns of a camera's controller before the camera spawns.
    public void CameraSpawned(NitroxId cameraId)
    {
        if (remoteControllers.ContainsKey(cameraId))
        {
            EnsureMovedByItsController(cameraId);
        }
    }
}

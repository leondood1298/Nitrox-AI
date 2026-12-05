using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Who controls which camera. A player takes a camera with an exclusive simulation lock and then says that it flies
///     it (<see cref="MapRoomCameraControlChanged" />). The lock alone is not control: a client also takes it while its Stalker carries the camera.
/// </summary>
internal sealed partial class ScannerRoomManager
{
    // The game's GameModeOption.NoEnergy, part of Creative
    private const int NO_ENERGY_GAME_MODE_OPTION = 16;

    // Written inside the gate, read from anywhere
    private readonly ConcurrentDictionary<NitroxId, ControlSession> controllers = new();

    // Tells a player who wants to control a camera from a client whose Stalker wants to carry it, until the lock request is answered
    private readonly HashSet<(NitroxId CameraId, SessionId SessionId)> pendingControllers = [];

    /// <summary>
    ///     Cameras whose control the server ended because their player took another one. The game releases the old camera
    ///     only once the new lock is granted, so that release is expected and changes nothing.
    /// </summary>
    private readonly HashSet<(NitroxId CameraId, SessionId SessionId)> switchedAwayFrom = [];

    /// <summary>
    ///     By controlling it, or while their Stalker carries it. Such a lock is only ended by the camera's own lifecycle,
    ///     never as a side effect of the player losing sight of the camera. Does not enter the gate.
    /// </summary>
    public bool IsControlledBy(NitroxId cameraId, Player player) =>
        simulationOwnershipData.TryGetLock(cameraId, out SimulationOwnershipData.PlayerLock currentLock) &&
        currentLock.Player.SessionId == player.SessionId && currentLock.LockType == SimulationLockType.EXCLUSIVE &&
        IsScannerCamera(cameraId);

    public bool TryGetController(NitroxId cameraId, out SessionId controller)
    {
        if (controllers.TryGetValue(cameraId, out ControlSession? session))
        {
            controller = session.SessionId;
            return true;
        }
        controller = default;
        return false;
    }

    /// <summary>
    ///     A Stalker's lock on a carried camera gives way to a player who said they are taking the camera, else a Stalker
    ///     that unloads mid-carry would leave it uncontrollable. Its client is told and makes the Stalker drop it.
    /// </summary>
    public async Task MakeWayForExclusiveRequestAsync(Player requester, SimulationOwnershipRequest request)
    {
        if (request.LockType != SimulationLockType.EXCLUSIVE || !IsScannerCamera(request.Id))
        {
            return;
        }
        using Hold held = await EnterAsync();
        // Only a Stalker's lock gives way, never a player's who controls the camera or is about to
        if (pendingControllers.Contains((request.Id, requester.SessionId)) &&
            simulationOwnershipData.TryGetLock(request.Id, out SimulationOwnershipData.PlayerLock heldLock) && heldLock.Player != requester &&
            heldLock.LockType == SimulationLockType.EXCLUSIVE && !controllers.ContainsKey(request.Id) && !pendingControllers.Contains((request.Id, heldLock.Player.SessionId)) &&
            simulationOwnershipData.RevokeIfOwner(request.Id, heldLock.Player))
        {
            CameraView camera = GetCamera(request.Id);
            diagnostics.RecordAccepted("control_preempt", camera.DockedRoom, request.Id, heldLock.Player.SessionId, camera.DockedSlot, $"exclusive_lock_taken_by_{requester.SessionId}");
        }
    }

    // Control begins with the grant, so nobody else's request can come between
    public async Task ExclusiveRequestAnsweredAsync(Player requester, SimulationOwnershipRequest request, bool acquired)
    {
        if (request.LockType != SimulationLockType.EXCLUSIVE || !IsScannerCamera(request.Id))
        {
            return;
        }
        using Hold held = await EnterAsync();
        if (!pendingControllers.Remove((request.Id, requester.SessionId)))
        {
            return;
        }
        if (acquired)
        {
            await BeginControlInGateAsync(requester, request.Id);
            return;
        }
        CameraView camera = GetCamera(request.Id);
        diagnostics.RecordRejected("control_acquire", camera.DockedRoom, request.Id, requester.SessionId, camera.DockedSlot, "locked");
    }

    /// <summary>
    ///     A player says they take a camera before asking for its exclusive lock, and controls it once they hold the lock.
    ///     A player who holds it already, because their Stalker carries the camera, controls it at once.
    /// </summary>
    public async Task SetControlAsync(Player sender, MapRoomCameraControlChanged packet)
    {
        using Hold held = await EnterAsync();
        if (!packet.IsControlling)
        {
            CameraView camera = GetCamera(packet.CameraId);
            bool hadSaidSo = pendingControllers.Remove((packet.CameraId, sender.SessionId));
            bool switchedAway = switchedAwayFrom.Remove((packet.CameraId, sender.SessionId));
            // A release can cross the end of control by the server, and another player may control the camera by then
            if (!IsController(packet.CameraId, sender.SessionId))
            {
                if (switchedAway)
                {
                    diagnostics.RecordAccepted("control_release", camera.DockedRoom, packet.CameraId, sender.SessionId, camera.DockedSlot, "ended_by_switch");
                }
                else if (!hadSaidSo)
                {
                    diagnostics.RecordRejected("control_release", camera.DockedRoom, packet.CameraId, sender.SessionId, camera.DockedSlot, "not_controller");
                }
                return;
            }
            EndControl(packet.CameraId, sender.SessionId);
            diagnostics.RecordAccepted("control_release", camera.DockedRoom, packet.CameraId, sender.SessionId, camera.DockedSlot);
            await SendToOthersAsync(sender, new MapRoomCameraControlChanged(packet.CameraId, sender.SessionId, false));
            return;
        }

        if (HoldsExclusively(packet.CameraId, sender))
        {
            await BeginControlInGateAsync(sender, packet.CameraId);
            return;
        }
        pendingControllers.Add((packet.CameraId, sender.SessionId));
    }

    private bool HoldsExclusively(NitroxId cameraId, Player player) =>
        simulationOwnershipData.TryGetLock(cameraId, out SimulationOwnershipData.PlayerLock heldLock) && heldLock.Player == player && heldLock.LockType == SimulationLockType.EXCLUSIVE;

    // A refusal is told to the simulating client, whose game shows the camera's view by then or is about to
    private async Task BeginControlInGateAsync(Player holder, NitroxId cameraId)
    {
        CameraView camera = GetCamera(cameraId);
        // The game's MapRoomCamera.CanBeControlled, judged by the server's battery and health; not from an inventory
        string? refusal = camera.WorldCamera == null ? "invalid_assoc" : GetUnusableReason(camera.State.Energy, camera.State.Health, holder.GameMode);
        if (refusal != null)
        {
            diagnostics.RecordRejected("control_acquire", camera.DockedRoom, cameraId, holder.SessionId, camera.DockedSlot, refusal);
            // The lock was taken to control the camera; what is left of it is simulating the camera
            await GiveUpExclusiveLockAsync(cameraId, holder);
            await ReplyAsync(holder, new MapRoomCameraControlChanged(cameraId, holder.SessionId, false));
            return;
        }

        knownCameraIds.TryAdd(cameraId, 0);
        if (IsController(cameraId, holder.SessionId))
        {
            return;
        }
        // A controller on record who is not the simulating player has lost the lock without saying so
        if (controllers.TryRemove(cameraId, out ControlSession? stale))
        {
            diagnostics.RecordAccepted("control_revoke", camera.DockedRoom, cameraId, stale.SessionId, camera.DockedSlot, "lock_lost");
            await SendToAllAsync(new MapRoomCameraControlChanged(cameraId, stale.SessionId, false));
        }
        // One camera at a time: the previous one's release may still be on its way or may never come
        NitroxId[] previousCameraIds = GetCamerasControlledBy(holder.SessionId).ToArray();
        controllers[cameraId] = new ControlSession(holder.SessionId);
        switchedAwayFrom.Remove((cameraId, holder.SessionId));
        diagnostics.RecordAccepted("control_acquire", camera.DockedRoom, cameraId, holder.SessionId, camera.DockedSlot);
        await SendToOthersAsync(holder, new MapRoomCameraControlChanged(cameraId, holder.SessionId, true));
        foreach (NitroxId previousCameraId in previousCameraIds)
        {
            if (EndControlOfLock(previousCameraId, holder.SessionId, "switch") is { } release)
            {
                switchedAwayFrom.Add((previousCameraId, holder.SessionId));
                await SendToAllAsync(release);
            }
            await GiveUpExclusiveLockAsync(previousCameraId, holder);
        }
    }

    // The one picture a controller may publish per control, kept for players who join while it is still controlled
    public async Task PublishPreviewAsync(Player sender, MapRoomCameraPreview packet)
    {
        using Hold held = await EnterAsync();
        CameraView camera = GetCamera(packet.CameraId);
        int width = 0;
        int height = 0;
        // Used up even by malformed data, so it cannot become an unbounded retry channel
        string? refusal = packet.CameraId == null || !controllers.TryGetValue(packet.CameraId, out ControlSession? session) || session.SessionId != sender.SessionId ? "not_controller" :
                          !TryUsePreview(session) ? "already_published" :
                          !MapRoomCameraPreviewImage.TryValidate(packet.JpegBytes, out width, out height) ? "invalid_jpeg" : null;
        if (refusal != null)
        {
            diagnostics.RecordRejected("preview", camera.DockedRoom, packet.CameraId, sender.SessionId, camera.State.CameraNumber, $"{refusal}_bytes_{packet.JpegBytes?.Length ?? 0}_{width}x{height}");
            return;
        }
        controllers[packet.CameraId].Preview = packet.JpegBytes;
        diagnostics.RecordAccepted("preview", camera.DockedRoom, packet.CameraId, sender.SessionId, camera.State.CameraNumber, $"bytes_{packet.JpegBytes.Length}_{width}x{height}");
        await SendToOthersAsync(sender, packet);
    }

    // Control is only announced when taken: a joiner would otherwise see the camera frozen and offered for control
    public async Task SendControlGrantsAsync(SessionId joinedSessionId)
    {
        if (controllers.IsEmpty)
        {
            return;
        }

        // Inside the gate: a release slipping in between would leave the joined player with a controller for good
        using Hold held = await EnterAsync();
        foreach ((NitroxId cameraId, ControlSession session) in controllers.ToArray())
        {
            CameraView camera = GetCamera(cameraId);
            if (camera.WorldCamera == null)
            {
                continue;
            }
            diagnostics.RecordAccepted("control_sync", camera.DockedRoom, cameraId, session.SessionId, camera.DockedSlot, "current_pilot_sent_to_joined_player");
            await packetSender.SendPacketAsync(new MapRoomCameraControlChanged(cameraId, session.SessionId, true), joinedSessionId);
            if (session.Preview != null)
            {
                await packetSender.SendPacketAsync(new MapRoomCameraPreview(cameraId, session.Preview), joinedSessionId);
            }
        }
    }

    // Inside the gate, so no other player can take one of the cameras before everyone was told the control ended
    public async Task<List<SimulationOwnershipData.RevokedLock>> RevokeLocksOfSessionAsync(SessionId sessionId)
    {
        using Hold held = await EnterAsync();
        List<SimulationOwnershipData.RevokedLock> revokedLocks = simulationOwnershipData.RevokeAllLocksForOwner(sessionId);
        pendingControllers.RemoveWhere(pending => pending.SessionId == sessionId);
        switchedAwayFrom.RemoveWhere(switched => switched.SessionId == sessionId);
        foreach (NitroxId cameraId in GetCamerasControlledBy(sessionId).ToArray())
        {
            if (EndControlOfLock(cameraId, sessionId, "disconnect") is { } release)
            {
                await SendToAllAsync(release);
            }
        }
        return revokedLocks;
    }

    internal static string? GetUnusableReason(float energy, float health, SubnauticaGameMode gameMode)
    {
        if (health <= 0f)
        {
            return "dead";
        }
        bool requiresPower = ((int)gameMode & NO_ENERGY_GAME_MODE_OPTION) == 0;
        return energy <= 0f && requiresPower ? "empty" : null;
    }

    // A change of simulation ownership says nothing about control, so this packet is needed too. Call inside the gate
    private MapRoomCameraControlChanged? EndControlOfLock(NitroxId cameraId, SessionId holder, string reason, CameraView? removedCamera = null)
    {
        if (!IsController(cameraId, holder))
        {
            return null;
        }
        EndControl(cameraId, holder);
        CameraView camera = removedCamera ?? GetCamera(cameraId);
        diagnostics.RecordAccepted("control_revoke", camera.DockedRoom, cameraId, holder, camera.DockedSlot, reason);
        return new MapRoomCameraControlChanged(cameraId, holder, false);
    }

    private MapRoomCameraControlChanged? EndAnyControl(NitroxId cameraId, string reason, CameraView? removedCamera = null) =>
        controllers.TryGetValue(cameraId, out ControlSession? session) ? EndControlOfLock(cameraId, session.SessionId, reason, removedCamera) : null;

    // A camera in a dock or the world keeps the player as its simulating client; nobody simulates one in an inventory
    private async Task GiveUpExclusiveLockAsync(NitroxId cameraId, Player holder)
    {
        if (!simulationOwnershipData.TryGetLock(cameraId, out SimulationOwnershipData.PlayerLock heldLock) || heldLock.Player != holder || heldLock.LockType != SimulationLockType.EXCLUSIVE)
        {
            return;
        }
        if (GetCamera(cameraId).WorldCamera is not { } worldCamera)
        {
            simulationOwnershipData.RevokeIfOwner(cameraId, holder);
            await SendToAllAsync(new SimulationOwnershipChange(cameraId, SessionId.SERVER_ID, SimulationLockType.TRANSIENT));
            return;
        }
        if (simulationOwnershipData.TryAcquire(cameraId, holder, SimulationLockType.TRANSIENT))
        {
            await SendToAllAsync(new SimulationOwnershipChange(cameraId, holder.SessionId, SimulationLockType.TRANSIENT, SimulationWhitelist.ShouldSimulateEntityMovement(worldCamera)));
        }
    }

    private void EndControl(NitroxId cameraId, SessionId controllerSessionId)
    {
        if (IsController(cameraId, controllerSessionId))
        {
            controllers.TryRemove(cameraId, out _);
        }
    }

    private bool IsController(NitroxId cameraId, SessionId sessionId) =>
        controllers.TryGetValue(cameraId, out ControlSession? session) && session.SessionId == sessionId;

    private static bool TryUsePreview(ControlSession session)
    {
        if (session.PreviewUsed)
        {
            return false;
        }
        session.PreviewUsed = true;
        return true;
    }

    private IEnumerable<NitroxId> GetCamerasControlledBy(SessionId controllerSessionId) =>
        controllers.Where(controller => controller.Value.SessionId == controllerSessionId).Select(controller => controller.Key);

    private sealed class ControlSession(SessionId sessionId)
    {
        public SessionId SessionId { get; } = sessionId;

        // Only read and written inside the gate
        public bool PreviewUsed { get; set; }

        public byte[]? Preview { get; set; }
    }
}

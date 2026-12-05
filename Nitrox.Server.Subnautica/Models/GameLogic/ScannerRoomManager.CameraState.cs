using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Light, battery, health and number of every camera, kept on its own entity as <see cref="MapRoomCameraMetadata" />.
/// </summary>
internal sealed partial class ScannerRoomManager
{
    // Never reused while the server runs: the game has one list of all cameras, and every screen cycles through all of them
    private int lastCameraNumber;

    /// <summary>
    ///     The light belongs to the player who simulates the camera exclusively (who flies it), battery and health to the
    ///     simulating player, the number and the dock to the server. A sender that set something else is sent the server's state.
    /// </summary>
    public MetadataUpdateResult TryAcceptCameraMetadata(Player sender, Entity target, MapRoomCameraMetadata requested)
    {
        using Hold held = Enter();
        CameraView camera = GetCamera(target.Id);
        if (camera.WorldCamera is not { } worldCamera)
        {
            // In an inventory nothing happens to a camera, and the id may be of something that is no camera at all
            diagnostics.RecordRejected("component", cameraId: target.Id, sessionId: sender.SessionId, reason: "invalid_assoc");
            return camera.Exists ? MetadataUpdateResult.RejectAndCorrect(camera.State) : MetadataUpdateResult.Reject;
        }

        MapRoomCameraMetadata stored = camera.State;
        // Read and stored while the lock cannot change hands, so two players' updates never end up mixed
        (bool simulates, MapRoomCameraMetadata accepted) = simulationOwnershipData.ExecuteForOwner(sender, [worldCamera.Id], ownedIds =>
        {
            bool isSimulatingPlayer = ownedIds.Contains(worldCamera.Id);
            bool holdsExclusively = isSimulatingPlayer && simulationOwnershipData.TryGetLock(worldCamera.Id, out SimulationOwnershipData.PlayerLock cameraLock) &&
                                    cameraLock.LockType == SimulationLockType.EXCLUSIVE;
            MapRoomCameraMetadata merged = Merge(stored, requested, holdsExclusively, isSimulatingPlayer && IsValidComponentState(requested.Energy, requested.Health));
            SetState(worldCamera, merged);
            return (isSimulatingPlayer, merged);
        });

        bool lightRefused = requested.LightOn != accepted.LightOn;
        bool componentsRefused = requested.Energy != accepted.Energy || requested.Health != accepted.Health;
        if (lightRefused)
        {
            diagnostics.RecordRejected("light", camera.DockedRoom, worldCamera.Id, sender.SessionId, reason: simulates ? "control_required" : "non_owner");
        }
        if (componentsRefused)
        {
            diagnostics.RecordRejected("component", camera.DockedRoom, worldCamera.Id, sender.SessionId, reason: simulates ? "invalid_value" : "non_owner");
        }
        RecordStateChange(camera, stored, accepted, sender);

        bool changed = !ReferenceEquals(accepted, stored);
        if (lightRefused || componentsRefused)
        {
            return changed ? MetadataUpdateResult.AcceptAndEcho(accepted) : MetadataUpdateResult.RejectAndCorrect(stored);
        }
        return changed ? MetadataUpdateResult.Accept(accepted) : MetadataUpdateResult.Reject;
    }

    // The simulating player can report the battery once more while the camera's removal is on its way, which is no error
    public void RejectMetadataForUnknownCamera(Player sender, NitroxId cameraId) =>
        diagnostics.RecordRejected("component", cameraId: cameraId, sessionId: sender.SessionId, reason: "removed");

    /// <summary>
    ///     Called before a camera's entity is replaced by one with the same id (picked up, dropped) or first stored: the
    ///     state the client built it with is dropped and the server's moves over. A new camera gets its number.
    /// </summary>
    public MapRoomCameraMetadata? KeepCameraStateOnReplacement(Entity replacement)
    {
        if (!IsCamera(replacement))
        {
            return null;
        }
        using Hold held = Enter();
        return KeepCameraStateOnReplacementInGate(replacement);
    }

    /// <returns>The state to store, which is <paramref name="stored" /> itself if nothing changes.</returns>
    internal static MapRoomCameraMetadata Merge(MapRoomCameraMetadata stored, MapRoomCameraMetadata requested, bool senderMaySetLight, bool senderMaySetComponents)
    {
        bool lightOn = senderMaySetLight ? requested.LightOn : stored.LightOn;
        float energy = senderMaySetComponents ? requested.Energy : stored.Energy;
        float health = senderMaySetComponents ? requested.Health : stored.Health;
        if (lightOn == stored.LightOn && energy == stored.Energy && health == stored.Health)
        {
            return stored;
        }
        return new MapRoomCameraMetadata(lightOn, energy, health, stored.CameraNumber, stored.DockingIndex);
    }

    internal static bool IsValidComponentState(float energy, float health) =>
        float.IsFinite(energy) && energy is >= 0f and <= MapRoomCameraMetadata.MAX_ENERGY &&
        float.IsFinite(health) && health is >= 0f and <= MapRoomCameraMetadata.MAX_HEALTH;

    internal static int GetEnergyBand(float energy) => MapRoomCameraMetadata.GetComponentBand(energy, MapRoomCameraMetadata.MAX_ENERGY);

    internal static int GetHealthBand(float health) => MapRoomCameraMetadata.GetComponentBand(health, MapRoomCameraMetadata.MAX_HEALTH);

    private MapRoomCameraMetadata KeepCameraStateOnReplacementInGate(Entity replacement)
    {
        MapRoomCameraMetadata state = entityRegistry.TryGetEntityById(replacement.Id, out Entity? current) && IsCamera(current) ? ReadState(current) : new MapRoomCameraMetadata();
        // A replacement is in an inventory or out in the world, never in a dock
        state = EnsureCameraNumber(state).WithDockingIndex(MapRoomCameraMetadata.NOT_DOCKED);
        SetState(replacement, state);
        knownCameraIds.TryAdd(replacement.Id, 0);
        return state;
    }

    // Battery and health only when they cross into another band: a flown camera's battery drains all the time
    private void RecordStateChange(CameraView camera, MapRoomCameraMetadata previous, MapRoomCameraMetadata stored, Player sender)
    {
        NitroxId cameraId = camera.Entity!.Id;
        if (previous.LightOn != stored.LightOn)
        {
            diagnostics.RecordAccepted("light", camera.DockedRoom, cameraId, sender.SessionId,
                reason: camera.DockedRoom == null ? stored.LightOn ? "on_loose" : "off_loose" : stored.LightOn ? "on" : "off");
        }
        if (camera.DockedRoom != null && GetEnergyBand(previous.Energy) != GetEnergyBand(stored.Energy))
        {
            diagnostics.RecordAccepted("component_energy", camera.DockedRoom, cameraId, sender.SessionId, reason: $"band_{GetEnergyBand(stored.Energy)}");
        }
        if (GetHealthBand(previous.Health) != GetHealthBand(stored.Health))
        {
            string reason = previous.Health > 0f && stored.Health <= 0f ? "death" : previous.Health <= 0f && stored.Health > 0f ? "repair" : $"band_{GetHealthBand(stored.Health)}";
            diagnostics.RecordAccepted("component_health", camera.DockedRoom, cameraId, sender.SessionId, reason: reason);
        }
    }

    private MapRoomCameraMetadata EnsureCameraNumber(MapRoomCameraMetadata state) =>
        state.CameraNumber > 0 ? state : state.WithCameraNumber(++lastCameraNumber);

    private static MapRoomCameraMetadata ReadState(Entity camera) => camera.Metadata as MapRoomCameraMetadata ?? new MapRoomCameraMetadata();

    private static void SetState(Entity camera, MapRoomCameraMetadata state) => camera.Metadata = state;
}

using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Only the client simulating a water filtration machine runs its timers and makes its items, and sends the timers as
///     metadata. The other clients count the timers down between reports, so a client taking the machine over goes on from there.
/// </summary>
public sealed class FiltrationMachines(IPacketSender packetSender, SimulationOwnership simulationOwnership, Items items)
{
    private const float PROGRESS_SEND_INTERVAL_SECONDS = 5f;

    // The machine updates once a second and is reported at the fifth or sixth; one more is slack
    internal const int FOLLOW_UPDATES_WITHOUT_REPORT = 7;

    // At zero the game makes the item, which only the simulating client does
    internal const float FOLLOW_FLOOR = 0.01f;

    private readonly Dictionary<NitroxId, Broadcast> lastBroadcastByMachine = [];

    private readonly Dictionary<NitroxId, Timers> lastUpdateByMachine = [];

    private readonly Dictionary<NitroxId, int> updatesSinceReportByMachine = [];

    public readonly record struct Broadcast(float Time, float TimeRemainingWater, float TimeRemainingSalt);

    public readonly record struct Timers(float TimeRemainingWater, float TimeRemainingSalt);

    // Not while joining or rebuilding the bases: the items the machine holds are still on their way
    public static bool FiltersHere(bool hasId, bool simulatedLocally, bool rebuildingBases, bool finishedLoading)
    {
        if (!hasId)
        {
            return true;
        }
        return simulatedLocally && !rebuildingBases && finishedLoading;
    }

    public static bool ShouldBroadcast(Broadcast? last, float now, float timeRemainingWater, float timeRemainingSalt, Timers? previousUpdate = null)
    {
        if (last is not { } previous)
        {
            return true;
        }
        if (previous.TimeRemainingWater == timeRemainingWater && previous.TimeRemainingSalt == timeRemainingSalt)
        {
            return false;
        }
        if (previousUpdate is { } before && before.TimeRemainingWater == timeRemainingWater && before.TimeRemainingSalt == timeRemainingSalt)
        {
            // Stopped since the last report (out of power): the other clients would count on
            return true;
        }
        // A timer that starts, stops or starts over (an item was made) does not wait
        if (IsRunning(previous.TimeRemainingWater) != IsRunning(timeRemainingWater) || IsRunning(previous.TimeRemainingSalt) != IsRunning(timeRemainingSalt) ||
            timeRemainingWater > previous.TimeRemainingWater || timeRemainingSalt > previous.TimeRemainingSalt)
        {
            return true;
        }
        return now - previous.Time >= PROGRESS_SEND_INTERVAL_SECONDS;
    }

    // The game counts a running timer down to zero and stops it in the same update
    private static bool IsRunning(float timeRemaining) => timeRemaining > 0f;

    public static bool FollowsHere(bool hasId, bool simulatedLocally, bool rebuildingBases, bool finishedLoading) => hasId && !simulatedLocally && !rebuildingBases && finishedLoading;

    public static bool MayFollow(int updatesSinceReport) => updatesSinceReport < FOLLOW_UPDATES_WITHOUT_REPORT;

    // As FiltrationMachine.UpdateFiltering moves it, but held at FOLLOW_FLOOR so nothing is made
    public static float FollowTimer(float timeRemaining, float step)
    {
        if (timeRemaining <= FOLLOW_FLOOR || step <= 0f)
        {
            return timeRemaining;
        }
        return System.Math.Max(timeRemaining - step, FOLLOW_FLOOR);
    }

    public void ReportReceived(NitroxId machineId) => updatesSinceReportByMachine[machineId] = 0;

    internal bool TryCountFollowedUpdate(NitroxId machineId)
    {
        int updates = updatesSinceReportByMachine.TryGetValue(machineId, out int counted) ? counted : 0;
        if (!MayFollow(updates))
        {
            return false;
        }
        updatesSinceReportByMachine[machineId] = updates + 1;
        return true;
    }

    // Draws no power: the simulating client does
    private void Follow(FiltrationMachine machine, NitroxId machineId)
    {
        if (!TryCountFollowedUpdate(machineId) || machine._constructed < 1f || (machine.timeRemainingWater <= 0f && machine.timeRemainingSalt <= 0f) ||
            !DayNightCycle.main)
        {
            return;
        }
        // From here on what FiltrationMachine.UpdateFiltering does
        float speed = DayNightCycle.main.dayNightSpeed;
        if (GameModeUtils.RequiresPower() && (!machine.powerRelay || machine.powerRelay.GetPower() < 0.85f * speed))
        {
            return;
        }
        float fast = machine.fastFiltering ? 80f : 1f;
        bool underwater = machine.IsUnderwater();
        machine.timeRemainingWater = FollowTimer(machine.timeRemainingWater, speed * fast * (underwater ? 1f : machine.atmosphericWaterScalar));
        machine.timeRemainingSalt = FollowTimer(machine.timeRemainingSalt, speed * fast * (underwater ? 1f : machine.atmosphericSaltScalar));
    }

    public static FiltrationMachineMetadata GetState(FiltrationMachine machine) => new(machine.timeRemainingWater, machine.timeRemainingSalt);

    private static bool IsLoaded() => Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted;

    public bool FiltersHere(FiltrationMachine machine)
    {
        bool hasId = machine.TryGetNitroxId(out NitroxId machineId);
        bool simulatedLocally = hasId && simulationOwnership.HasAnyLockType(machineId);
        bool rebuildingBases = BasePowerSources.IsRebuildingBases();
        bool loaded = IsLoaded();
        if (FiltersHere(hasId, simulatedLocally, rebuildingBases, loaded))
        {
            if (hasId)
            {
                updatesSinceReportByMachine.Remove(machineId);
            }
            return true;
        }
        // Taking the machine over later then sends its state at once
        lastBroadcastByMachine.Remove(machineId);
        lastUpdateByMachine.Remove(machineId);
        if (FollowsHere(hasId, simulatedLocally, rebuildingBases, loaded))
        {
            Follow(machine, machineId);
        }
        // The model shows whether it works and the item it holds, as the game's update would refresh it
        BaseFiltrationMachineGeometry model = machine.GetModel();
        if (model)
        {
            model.SetDirty();
        }
        return false;
    }

    public void BroadcastIfSimulated(FiltrationMachine machine)
    {
        if (!machine.TryGetNitroxId(out NitroxId machineId) ||
            !FiltersHere(true, simulationOwnership.HasAnyLockType(machineId), BasePowerSources.IsRebuildingBases(), IsLoaded()))
        {
            return;
        }
        if (TryCreateUpdate(machineId, GetState(machine), Time.realtimeSinceStartup, out EntityMetadataUpdate update))
        {
            packetSender.Send(update);
        }
    }

    internal bool TryCreateUpdate(NitroxId machineId, FiltrationMachineMetadata state, float now, out EntityMetadataUpdate update)
    {
        update = null;
        Broadcast? last = lastBroadcastByMachine.TryGetValue(machineId, out Broadcast previous) ? previous : null;
        Timers? previousUpdate = lastUpdateByMachine.TryGetValue(machineId, out Timers before) ? before : null;
        lastUpdateByMachine[machineId] = new Timers(state.TimeRemainingWater, state.TimeRemainingSalt);
        if (!ShouldBroadcast(last, now, state.TimeRemainingWater, state.TimeRemainingSalt, previousUpdate))
        {
            return false;
        }
        lastBroadcastByMachine[machineId] = new Broadcast(now, state.TimeRemainingWater, state.TimeRemainingSalt);
        update = new EntityMetadataUpdate(machineId, state);
        return true;
    }

    /// <summary>
    ///     Stands in for FiltrationMachine.Spawn, which picks the new item up before it puts it away: the item is reported
    ///     once, as an inventory item of the machine, rather than as a pickup.
    /// </summary>
    public bool LetGameSpawn(FiltrationMachine machine, GameObject prefab, ref bool spawned)
    {
        if (!machine.TryGetNitroxId(out NitroxId machineId))
        {
            return true;
        }
        spawned = false;
        // Also refuses the filterwater and filtersalt commands on a client that does not simulate the machine
        if (!FiltersHere(true, simulationOwnership.HasAnyLockType(machineId), BasePowerSources.IsRebuildingBases(), IsLoaded()))
        {
            return false;
        }

        // From here on what FiltrationMachine.Spawn does
        Vector2int size = TechData.GetItemSize(prefab.GetComponent<Pickupable>().GetTechType());
        ItemsContainer container = machine.storageContainer.container;
        if (!container.HasRoomFor(size.x, size.y))
        {
            return false;
        }
        Pickupable item = Object.Instantiate(prefab).GetComponent<Pickupable>();
        using (PacketSuppressor<PickupItem>.Suppress())
        {
            item.Pickup(false);
        }
        using (PacketSuppressor<EntityReparented>.Suppress())
        {
            container.UnsafeAdd(new InventoryItem(item));
        }
        items.MovedIntoInventory(item.gameObject, machineId);
        spawned = true;
        return false;
    }
}

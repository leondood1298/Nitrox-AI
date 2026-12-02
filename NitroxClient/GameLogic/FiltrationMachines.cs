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
///     A base's water filtration machine as this client sees it. The game runs its two timers in every player's game,
///     and each game puts water and salt of its own into the machine. Only the player simulating the machine runs them
///     here: that player makes the items, as inventory items of the machine's entity, and tells everyone the timers as
///     the machine's metadata.
///     <para>
///     Everyone else counts the running timers down along with it between two reports (<see cref="Follow" />), without
///     making anything or drawing power. The base can go to another player at any time, and at a disconnect the leaving
///     game has no chance to say where its timers stood: the new simulating player goes on from its own count, which
///     is at most a fraction of an update off, instead of from a report up to <see cref="PROGRESS_SEND_INTERVAL_SECONDS" />
///     old.
///     </para>
/// </summary>
public sealed class FiltrationMachines(IPacketSender packetSender, SimulationOwnership simulationOwnership, Items items)
{
    /// <summary>
    ///     How often the timers of a running machine are sent when nothing else about them changed. Each player's
    ///     display shows the progress in percent; the water timer moves one percent in 8.4 seconds and the salt timer in
    ///     4.2. A guess at often enough to look alive without a packet a second per machine.
    /// </summary>
    private const float PROGRESS_SEND_INTERVAL_SECONDS = 5f;

    /// <summary>
    ///     How many of its updates a game that does not simulate a machine counts the timers down after the last report.
    ///     The game updates the machine once a second; a running machine is reported at the first update
    ///     <see cref="PROGRESS_SEND_INTERVAL_SECONDS" /> after the last report, the fifth or sixth, and the report takes
    ///     a moment to arrive. One more is slack for the two games' updates not falling at the same moment. A machine
    ///     whose simulating player stopped running it without saying so (that game is rebuilding its bases, or its
    ///     copy of the base's power differs from this one's) is not counted further than this.
    /// </summary>
    internal const int FOLLOW_UPDATES_WITHOUT_REPORT = 7;

    /// <summary>
    ///     Where a game that does not simulate a machine stops a timer it counts down: just above zero. At zero the game
    ///     makes the item, and that is for the simulating player alone; one who takes the machine over makes it at its
    ///     next update.
    /// </summary>
    internal const float FOLLOW_FLOOR = 0.01f;

    private readonly Dictionary<NitroxId, Broadcast> lastBroadcastByMachine = [];

    /// <summary>
    ///     The timers of a machine this client simulates after its previous update.
    /// </summary>
    private readonly Dictionary<NitroxId, Timers> lastUpdateByMachine = [];

    /// <summary>
    ///     For a machine this client does not simulate: its updates since the last report or since it stopped
    ///     simulating the machine.
    /// </summary>
    private readonly Dictionary<NitroxId, int> updatesSinceReportByMachine = [];

    /// <summary>
    ///     What this client last sent for a machine it simulates.
    /// </summary>
    /// <param name="Time">Time.realtimeSinceStartup when it was sent.</param>
    public readonly record struct Broadcast(float Time, float TimeRemainingWater, float TimeRemainingSalt);

    public readonly record struct Timers(float TimeRemainingWater, float TimeRemainingSalt);

    /// <summary>
    ///     Whether this client runs a machine's timers and makes its items.
    ///     <para>
    ///     Not while joining or while rebuilding the bases from a resync: the items the machine already holds are then
    ///     still on their way, and the machine would fill up again on top of them.
    ///     </para>
    /// </summary>
    public static bool FiltersHere(bool hasId, bool simulatedLocally, bool rebuildingBases, bool finishedLoading)
    {
        if (!hasId)
        {
            // Not a synchronized entity: it behaves as in the game
            return true;
        }
        return simulatedLocally && !rebuildingBases && finishedLoading;
    }

    /// <summary>
    ///     Decides whether the timers of a machine this client simulates are sent now.
    /// </summary>
    /// <param name="last">What was sent last for this machine, or null when nothing was.</param>
    /// <param name="previousUpdate">The timers after the machine's previous update, or null when unknown.</param>
    public static bool ShouldBroadcast(Broadcast? last, float now, float timeRemainingWater, float timeRemainingSalt, Timers? previousUpdate = null)
    {
        if (last is not { } previous)
        {
            return true;
        }
        if (previous.TimeRemainingWater == timeRemainingWater && previous.TimeRemainingSalt == timeRemainingSalt)
        {
            // Idle, full or without power: there is nothing new
            return false;
        }
        if (previousUpdate is { } before && before.TimeRemainingWater == timeRemainingWater && before.TimeRemainingSalt == timeRemainingSalt)
        {
            // The timers stopped moving (the base ran out of power) since the last report: the others count down
            // along with this game and stop where they hear it stopped
            return true;
        }
        // A timer that starts or stops changes what the display says and whether the machine works, and one that
        // started over has made an item; neither waits
        if (IsRunning(previous.TimeRemainingWater) != IsRunning(timeRemainingWater) || IsRunning(previous.TimeRemainingSalt) != IsRunning(timeRemainingSalt) ||
            timeRemainingWater > previous.TimeRemainingWater || timeRemainingSalt > previous.TimeRemainingSalt)
        {
            return true;
        }
        return now - previous.Time >= PROGRESS_SEND_INTERVAL_SECONDS;
    }

    /// <summary>
    ///     A stopped timer is <see cref="FiltrationMachineMetadata.IDLE" />; the game counts a running one down to zero
    ///     and stops it in the same update.
    /// </summary>
    private static bool IsRunning(float timeRemaining) => timeRemaining > 0f;

    /// <summary>
    ///     Whether this client counts down the timers of a machine it does not simulate. Not while joining or
    ///     rebuilding the bases, when the state that arrives is the one the machine spawns with.
    /// </summary>
    public static bool FollowsHere(bool hasId, bool simulatedLocally, bool rebuildingBases, bool finishedLoading) => hasId && !simulatedLocally && !rebuildingBases && finishedLoading;

    /// <summary>
    ///     Whether a game that does not simulate a machine still counts down at this update, after
    ///     <paramref name="updatesSinceReport" /> updates without a report.
    /// </summary>
    public static bool MayFollow(int updatesSinceReport) => updatesSinceReport < FOLLOW_UPDATES_WITHOUT_REPORT;

    /// <summary>
    ///     A timer of a machine simulated elsewhere after one update, as FiltrationMachine.UpdateFiltering moves it,
    ///     but held at <see cref="FOLLOW_FLOOR" />: a stopped timer stays stopped and nothing is made.
    /// </summary>
    /// <param name="step">What the game's update takes off the timer: 0 when the machine has no power.</param>
    public static float FollowTimer(float timeRemaining, float step)
    {
        if (timeRemaining <= FOLLOW_FLOOR || step <= 0f)
        {
            return timeRemaining;
        }
        return System.Math.Max(timeRemaining - step, FOLLOW_FLOOR);
    }

    /// <summary>
    ///     To be called when a report of a machine's timers was applied.
    /// </summary>
    public void ReportReceived(NitroxId machineId) => updatesSinceReportByMachine[machineId] = 0;

    /// <summary>
    ///     Counts this update for a machine simulated elsewhere.
    /// </summary>
    /// <returns>Whether the timers are to be counted down at this update.</returns>
    internal bool TryCountFollowedUpdate(NitroxId machineId)
    {
        // Not heard of yet: count from now, as after a report. This game just gave the machine away, or it is new.
        int updates = updatesSinceReportByMachine.TryGetValue(machineId, out int counted) ? counted : 0;
        if (!MayFollow(updates))
        {
            return false;
        }
        updatesSinceReportByMachine[machineId] = updates + 1;
        return true;
    }

    /// <summary>
    ///     Counts down the timers of a machine another player simulates, as the game's update would, so that this game
    ///     can go on from where the machine stands if the machine comes to it. Draws no power: the simulating player
    ///     does.
    /// </summary>
    private void Follow(FiltrationMachine machine, NitroxId machineId)
    {
        if (!TryCountFollowedUpdate(machineId) || machine._constructed < 1f || (machine.timeRemainingWater <= 0f && machine.timeRemainingSalt <= 0f) ||
            !DayNightCycle.main)
        {
            return;
        }
        // From here on what FiltrationMachine.UpdateFiltering does, as this game's copy of the base's power has it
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

    /// <inheritdoc cref="FiltersHere(bool, bool, bool, bool)" />
    /// <remarks>
    ///     A machine that does not filter here still has its model refreshed, as the game's update would have: the
    ///     model shows whether it works and the item it holds.
    /// </remarks>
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
                // Giving the machine away later counts from then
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
        BaseFiltrationMachineGeometry model = machine.GetModel();
        if (model)
        {
            model.SetDirty();
        }
        return false;
    }

    /// <summary>
    ///     Tells everyone the timers of a machine this client simulates, when <see cref="ShouldBroadcast" /> says they
    ///     are due. Called after each of the machine's updates, which the game runs once a second.
    /// </summary>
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

    /// <summary>
    ///     Returns the update to send for a simulated machine, and remembers it as sent, when <see cref="ShouldBroadcast" />
    ///     says it is due.
    /// </summary>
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
    ///     Stands in for FiltrationMachine.Spawn, which puts a new bottle of water or lump of salt into the machine.
    ///     <para>
    ///     The game picks the new item up before it puts it away. Nitrox would report that as an item the player picked
    ///     up: the others would get it in this player's inventory and then see it move into the machine, if it had
    ///     spawned by then. The item is reported once, as an inventory item of the machine, instead.
    ///     </para>
    /// </summary>
    /// <param name="spawned">Set to what the game's method returns: whether an item was made.</param>
    /// <returns>False if the game's own method must not run.</returns>
    public bool LetGameSpawn(FiltrationMachine machine, GameObject prefab, ref bool spawned)
    {
        if (!machine.TryGetNitroxId(out NitroxId machineId))
        {
            return true;
        }
        spawned = false;
        // Also refuses the game's filterwater and filtersalt commands of a player who does not simulate the machine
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

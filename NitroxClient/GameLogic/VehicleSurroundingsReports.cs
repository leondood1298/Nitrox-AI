using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Tells the server, for every Seamoth and Prawn Suit in this game, whether the world around it is built here: what
///     the vehicle's WorldSettledTracker says. The game holds an unpiloted vehicle still (kinematic) where it is not
///     (<c>Vehicle.ShouldSetKinematic</c>), so this is exactly whether this game could simulate the vehicle. The tracker
///     runs on every copy of the vehicle, also one that follows another player (a MovementReplicator does not touch
///     it), so every game can say it, whoever simulates the vehicle.
///     <para>
///         Becoming settled is told at once. Becoming unsettled only once it has lasted <see cref="UNSETTLED_SECONDS" />,
///         so that a streaming hiccup does not hand the vehicle around. Each vehicle is told once when it appears in
///         this game (so every vehicle after a join) and then only when that changes; there are no repeats.
///     </para>
/// </summary>
public sealed class VehicleSurroundingsReports(IPacketSender packetSender)
{
    /// <summary>
    ///     How long the world around a vehicle has to stay unsettled before the server is told. After a warp or a
    ///     teleport next to a vehicle the world stayed unbuilt for 1.6 s to more than 4.3 s in a game that then
    ///     simulated it normally, and a game that just received a vehicle the same. Telling the server earlier sent the
    ///     vehicle away from a player who could simulate it a moment later. A holder that really left keeps the vehicle
    ///     still for this long before it is handed on: short against the minutes a vehicle hung before.
    /// </summary>
    internal const float UNSETTLED_SECONDS = 5f;

    /// <summary>
    ///     A vehicle not looked at for longer than this (inactive, or the game stood still) starts its unsettled time
    ///     over. The tracker runs at every physics step.
    /// </summary>
    internal const float MAX_OBSERVE_GAP_SECONDS = 1f;

    private readonly Dictionary<WorldSettledTracker, Entry> entriesByTracker = [];
    private readonly List<NitroxId> pendingSettled = [];
    private readonly List<NitroxId> pendingUnsettled = [];
    private float pendingSince = -1f;

    internal sealed class State
    {
        public bool? Reported;
        public float? UnsettledSince;
        public float? LastObserved;
    }

    private sealed class Entry
    {
        public Vehicle Vehicle;
        public readonly State State = new();
    }

    /// <summary>
    ///     Decides what to tell the server about a vehicle whose tracker says <paramref name="settled" /> now.
    /// </summary>
    /// <returns>The state to report, or null when nothing is to be told.</returns>
    internal static bool? Decide(State state, bool settled, float now)
    {
        if (state.LastObserved is { } last && now - last > MAX_OBSERVE_GAP_SECONDS)
        {
            state.UnsettledSince = null;
        }
        state.LastObserved = now;
        if (settled)
        {
            state.UnsettledSince = null;
            if (state.Reported == true)
            {
                return null;
            }
            state.Reported = true;
            return true;
        }
        state.UnsettledSince ??= now;
        if (state.Reported == false || now - state.UnsettledSince.Value < UNSETTLED_SECONDS)
        {
            return null;
        }
        state.Reported = false;
        return false;
    }

    /// <summary>
    ///     Called after a WorldSettledTracker has updated, at every physics step of every vehicle in this game.
    /// </summary>
    public void Observe(WorldSettledTracker tracker)
    {
        float now = Time.fixedTime;
        // What the previous steps found goes in one packet, which after a join carries every vehicle
        if (now != pendingSince)
        {
            Flush();
            pendingSince = now;
        }
        if (!entriesByTracker.TryGetValue(tracker, out Entry entry))
        {
            if (!tracker.TryGetComponentInParent(out Vehicle vehicle, true))
            {
                return;
            }
            entry = new Entry { Vehicle = vehicle };
            entriesByTracker[tracker] = entry;
        }
        if (!entry.Vehicle || !entry.Vehicle.TryGetNitroxId(out NitroxId vehicleId))
        {
            return;
        }
        if (Decide(entry.State, tracker.worldSettled, now) is { } report)
        {
            (report ? pendingSettled : pendingUnsettled).Add(vehicleId);
        }
    }

    private void Flush()
    {
        if (pendingSettled.Count == 0 && pendingUnsettled.Count == 0)
        {
            return;
        }
        packetSender.Send(new VehicleSurroundingsReport([.. pendingSettled], [.. pendingUnsettled]));
        pendingSettled.Clear();
        pendingUnsettled.Clear();
    }
}

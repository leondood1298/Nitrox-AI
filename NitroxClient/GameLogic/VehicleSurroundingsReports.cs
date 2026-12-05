using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Tells the server whether the world around each Seamoth and Prawn Suit is built here (WorldSettledTracker), i.e.
///     whether we could simulate it: the game keeps an unpiloted vehicle kinematic otherwise (<c>Vehicle.ShouldSetKinematic</c>).
///     Becoming unsettled is only told once it lasted <see cref="UNSETTLED_SECONDS" />, so a streaming hiccup does not hand the vehicle around.
/// </summary>
public sealed class VehicleSurroundingsReports(IPacketSender packetSender)
{
    internal const float UNSETTLED_SECONDS = 5f;

    // A vehicle not looked at for longer (inactive, or the game stood still) starts its unsettled time over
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

    public void Observe(WorldSettledTracker tracker)
    {
        float now = Time.fixedTime;
        // What the previous step found goes in one packet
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

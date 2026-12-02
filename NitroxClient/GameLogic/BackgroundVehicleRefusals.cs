using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;

namespace NitroxClient.GameLogic;

/// <summary>
///     Tells the server when this game cannot simulate a vehicle it holds in the background. The game holds an
///     unpiloted vehicle still (kinematic) while the world around it is not active and built
///     (<c>Vehicle.ShouldSetKinematic</c>, <c>WorldSettledTracker</c>), and only the game knows when that is: the
///     server's distances were measured to be off by more than ten metres in both directions. The server then gives the
///     vehicle to a player who has that world loaded, or leaves it here if nobody has.
///     <para>
///         A Cyclops is not covered: nothing in the game holds it still for the world around it (it has no
///         WorldSettledTracker, and Nitrox switches FreezeRigidbodyWhenFar off).
///     </para>
/// </summary>
public sealed class BackgroundVehicleRefusals(IPacketSender packetSender, SimulationOwnership simulationOwnership)
{
    /// <summary>
    ///     How long the world around a held vehicle has to stay unsettled before the server is told. A teleport or a
    ///     hand-over to a player who just arrived leaves the world unbuilt for a moment that settles by itself, and a
    ///     refusal then would send the vehicle away for nothing. Long enough for the clipmap's colliders to be built
    ///     after such a moment (under a second when the world is streaming normally), short against the minutes a
    ///     vehicle was measured to hang.
    /// </summary>
    internal const float UNSETTLED_SECONDS = 1.5f;

    /// <summary>
    ///     How often the server is told again while the vehicle stays held still. The server forgets a refusal once the
    ///     player or the vehicle has moved; a game that still cannot simulate it says so again within this time.
    /// </summary>
    internal const float RESEND_SECONDS = 5f;

    /// <summary>
    ///     A vehicle not looked at for longer than this (it was not held here in between, or the game stood still)
    ///     starts over: an unsettled time from before does not carry on. The checks come many times a second.
    /// </summary>
    internal const float MAX_CHECK_GAP_SECONDS = 1f;

    private readonly Dictionary<NitroxId, State> statesById = [];

    internal sealed class State
    {
        public float? UnsettledSince;
        public float? LastSent;
        public float? LastChecked;
    }

    /// <summary>
    ///     Decides whether the server is to be told now that this game cannot simulate the vehicle.
    /// </summary>
    /// <param name="heldInBackground">
    ///     This game holds the vehicle with a transient lock, nobody pilots it, it is not docked and it is fully
    ///     constructed: the only cases in which the game holds it still for the world around it.
    /// </param>
    /// <param name="worldSettled">What the vehicle's WorldSettledTracker says.</param>
    internal static bool ShouldTell(State state, bool heldInBackground, bool worldSettled, float now)
    {
        bool resumed = state.LastChecked is { } lastChecked && now - lastChecked > MAX_CHECK_GAP_SECONDS;
        state.LastChecked = now;
        if (!heldInBackground || worldSettled || resumed)
        {
            // A later episode is told as soon as it has lasted long enough, not after the resend time of this one
            state.UnsettledSince = null;
            state.LastSent = null;
            return false;
        }
        state.UnsettledSince ??= now;
        if (now - state.UnsettledSince.Value < UNSETTLED_SECONDS)
        {
            return false;
        }
        if (state.LastSent is { } lastSent && now - lastSent < RESEND_SECONDS)
        {
            return false;
        }
        state.LastSent = now;
        return true;
    }

    /// <summary>
    ///     Called regularly for each vehicle this game broadcasts the movement of.
    /// </summary>
    public void Check(NitroxId vehicleId, Vehicle vehicle, float now)
    {
        if (!statesById.TryGetValue(vehicleId, out State state))
        {
            state = new State();
            statesById[vehicleId] = state;
        }
        bool heldInBackground = simulationOwnership.TryGetLockType(vehicleId, out SimulationLockType lockType) && lockType == SimulationLockType.TRANSIENT &&
                                !vehicle.GetPilotingMode() && !vehicle.docked && (!vehicle.vfxConstructing || vehicle.vfxConstructing.IsConstructed());
        bool worldSettled = !vehicle.worldSettledTracker || vehicle.worldSettledTracker.worldSettled;
        bool isRepeat = state.LastSent != null;
        if (ShouldTell(state, heldInBackground, worldSettled, now))
        {
            packetSender.Send(new SimulationOwnershipRelease(vehicleId));
            if (isRepeat)
            {
                // Told again every few seconds for as long as it lasts: only the first time is logged
                return;
            }
            Log.Info($"[OWN1] Vehicle {vehicleId} is held still here: the world around it has not been built for {now - state.UnsettledSince:0.0} s");
        }
    }
}

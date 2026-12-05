using System;
using System.Collections.Generic;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.Communication;

/// <summary>
///     Decides what happens to a packet that arrives before the client is in the multiplayer world. Before the join request
///     everything but session packets is dropped; until the snapshot is applied packets are held and replayed in order.
///     A held packet is either already in the snapshot (replaying it must change nothing) or newer than it.
/// </summary>
public sealed class LoadingPacketGate
{
    public enum Policy
    {
        HOLD,

        /// <summary>Processed right away: the session itself, not the world.</summary>
        IMMEDIATE,

        /// <summary>Thrown away: something passing that the next packet of its kind replaces.</summary>
        DROP
    }

    public enum Phase
    {
        NOT_JOINING,

        /// <summary>Asked to join: queued, loading or applying the snapshot.</summary>
        LOADING,

        IN_GAME
    }

    private static readonly HashSet<Type> immediateTypes =
    [
        typeof(MultiplayerSessionPolicy),
        typeof(MultiplayerSessionReservation),
        typeof(JoinQueueInfo),
        typeof(InitialPlayerSync),
        typeof(InitialSyncTransfer),
        typeof(PlayerKicked),
        typeof(ServerStopped),
        typeof(DiscordRequestIP)
    ];

    private static readonly HashSet<Type> droppedTypes =
    [
        typeof(PlayerMovement),
        typeof(PlayerInCyclopsMovement),
        typeof(VehicleMovements),
        typeof(GrapplingHookMovement),
        typeof(EntityTransformUpdates),
        typeof(FootstepPacket),
        typeof(FMODAssetPacket),
        typeof(FMODCustomEmitterPacket),
        typeof(FMODStudioEmitterPacket),
        typeof(FMODEventInstancePacket),
        typeof(CreatureBitePlayed),
        typeof(TorpedoShot),
        typeof(TorpedoHit),
        typeof(TorpedoTargetAcquired),
        typeof(StasisSphereShot),
        typeof(StasisSphereHit),
        typeof(CyclopsDecoyLaunch),
        typeof(CyclopsDecoyUpdate),
        // The hull's health is in the snapshot
        typeof(CyclopsDamaged),
        typeof(PlayerStats),
        // A loading player is not in bed and must not get the sleep screen
        typeof(SleepStatusUpdate),
        typeof(SleepComplete)
    ];

    private readonly Queue<Packet> held = new();

    public Phase CurrentPhase { get; private set; } = Phase.NOT_JOINING;

    public int HeldCount => held.Count;

    public static Policy PolicyOf(Type packetType)
    {
        if (immediateTypes.Contains(packetType))
        {
            return Policy.IMMEDIATE;
        }
        if (droppedTypes.Contains(packetType))
        {
            return Policy.DROP;
        }
        return Policy.HOLD;
    }

    public void OnJoinRequested()
    {
        if (CurrentPhase == Phase.NOT_JOINING)
        {
            CurrentPhase = Phase.LOADING;
        }
    }

    /// <returns>True if the packet is to be processed now; otherwise it was held or dropped.</returns>
    public bool Admit(Packet packet)
    {
        if (CurrentPhase == Phase.IN_GAME)
        {
            return true;
        }
        switch (PolicyOf(packet.GetType()))
        {
            case Policy.IMMEDIATE:
                return true;
            case Policy.HOLD when CurrentPhase == Phase.LOADING:
                held.Enqueue(packet);
                return false;
            default:
                return false;
        }
    }

    // Packets arriving while the replay runs are held behind the others, so they keep their order
    public bool TryTakeHeld(out Packet packet)
    {
        if (held.Count == 0)
        {
            packet = null;
            return false;
        }
        packet = held.Dequeue();
        return true;
    }

    public void FinishLoading()
    {
        CurrentPhase = Phase.IN_GAME;
    }

    public List<Packet> Release()
    {
        List<Packet> released = [.. held];
        held.Clear();
        CurrentPhase = Phase.IN_GAME;
        return released;
    }
}

using System.Collections.Frozen;
using System.Collections.Generic;

namespace Nitrox.Server.Subnautica.Models.Packets.Core;

/// <summary>
///     Of the packets without a server processor, only those in <see cref="RELAYED" /> are passed on, so that a modified
///     client cannot send everyone a packet only the server should send (a rank, a setting, a story event).
///     A test checks that every packet type has a processor, is in <see cref="RELAYED" /> or is known to come only from the server.
/// </summary>
internal static class PacketRelayPolicy
{
    public static readonly FrozenSet<Type> RELAYED = new HashSet<Type>
    {
        typeof(CoffeeMachineUse),
        typeof(CyclopsDamaged),
        typeof(CyclopsDecoyLaunch),
        typeof(CyclopsDecoyUpdate),
        typeof(CyclopsFireSuppression),
        typeof(ExosuitArmActionPacket),
        typeof(FireExtinguisherUsed),
        typeof(GrapplingHookMovement),
        typeof(PlayerCinematicControllerCall),
        typeof(PlayerPropulsionGrab),
        typeof(SeamothModulesAction),
        typeof(SeaTreaderChunkPickedUp),
        typeof(SmallStorageLidChanged),
        typeof(SpotLightTargetChanged),
        typeof(StasisSphereHit),
        typeof(StasisSphereShot),
        typeof(TorpedoHit),
        typeof(TorpedoShot),
        typeof(TorpedoTargetAcquired),
        typeof(VendingMachineUse),
        typeof(WelderUse)
    }.ToFrozenSet();

    public static bool IsRelayed(Type packetType) => RELAYED.Contains(packetType);
}

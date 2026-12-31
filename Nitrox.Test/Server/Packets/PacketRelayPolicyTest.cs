using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.Logger;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Test.Server.Packets;

/// <summary>
///     The server passed every packet without a processor of its own on to the other players, also packets only the server
///     should send (ranks, settings, story events), so a modified game could send them to everyone.
/// </summary>
[TestClass]
public sealed class PacketRelayPolicyTest
{
    /// <summary>
    ///     Packets only the server sends (or that no client sends any more). One received from a client is dropped.
    /// </summary>
    private static readonly HashSet<Type> sentOnlyByServer =
    [
        typeof(AuroraAndTimeUpdate),
        typeof(BuildingDesyncWarning),
        typeof(BuildingResync),
        typeof(DeathMarkersChanged),
        typeof(DebugStartMapPacket),
        typeof(DeconstructionBegin),
        typeof(Disconnect),
        typeof(DropSimulationOwnership),
        typeof(FastCheatChanged),
        typeof(FMODActiveLoops),
        typeof(GameModeChanged),
        typeof(InitialPlayerSync),
        typeof(InitialSyncTransfer),
        typeof(ItemClaimLost),
        typeof(ItemPosition),
        typeof(JoinQueueInfo),
        typeof(KeepInventoryChanged),
        typeof(MultiplayerSessionPolicy),
        typeof(MultiplayerSessionReservation),
        typeof(MutePlayer),
        typeof(PermsChanged),
        typeof(PictureFrameImage),
        typeof(PictureFrameRefused),
        typeof(PlanterSlotTaken),
        typeof(PlayerJoinedMultiplayerSession),
        typeof(PlayerKicked),
        typeof(PlayerTeleported),
        typeof(PlayerTimeCapsuleContent),
        typeof(PlaySunbeamEvent),
        typeof(RocketLaunch),
        typeof(RocketLaunchRefused),
        typeof(RocketResync),
        typeof(ServerStopped),
        typeof(SimulationOwnershipChange),
        typeof(SimulationOwnershipResponse),
        typeof(SleepComplete),
        typeof(SleepStatusUpdate),
        typeof(SpawnEntities),
        typeof(TimeChange)
    ];

    [TestMethod]
    public void EveryPacketTypeIsProcessedRelayedOrSentOnlyByTheServer()
    {
        HashSet<Type> processed = GetTypesWithServerProcessor();
        Type[] packetTypes = typeof(Packet).Assembly.GetTypes()
                                           .Concat(typeof(SubnauticaInGameLogger).Assembly.GetTypes())
                                           .Where(type => typeof(Packet).IsAssignableFrom(type) && type.IsClass && !type.IsAbstract)
                                           .ToArray();

        string[] unclassified = packetTypes.Where(type => !processed.Contains(type) && !PacketRelayPolicy.RELAYED.Contains(type) && !sentOnlyByServer.Contains(type))
                                           .Select(type => type.Name)
                                           .Order()
                                           .ToArray();

        string.Join(", ", unclassified).Should().BeEmpty("a new packet type must be put in PacketRelayPolicy.RELAYED, or in the list here if only the server sends it");
    }

    [TestMethod]
    public void NoPacketTypeIsInTwoClasses()
    {
        HashSet<Type> processed = GetTypesWithServerProcessor();

        PacketRelayPolicy.RELAYED.Intersect(sentOnlyByServer).Should().BeEmpty();
        PacketRelayPolicy.RELAYED.Intersect(processed).Should().BeEmpty("a packet with a processor is not passed on by the default one");
    }

    [TestMethod]
    public void PacketsOnlyTheServerSendsAreNotRelayed()
    {
        PacketRelayPolicy.IsRelayed(typeof(PermsChanged)).Should().BeFalse();
        PacketRelayPolicy.IsRelayed(typeof(KeepInventoryChanged)).Should().BeFalse();
    }

    private static HashSet<Type> GetTypesWithServerProcessor()
    {
        HashSet<Type> types = [];
        foreach (Type type in typeof(PacketRelayPolicy).Assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }))
        {
            foreach (Type implemented in type.GetInterfaces().Where(i => i.IsGenericType))
            {
                Type definition = implemented.GetGenericTypeDefinition();
                if (definition != typeof(IAuthPacketProcessor<>) && definition != typeof(IAnonPacketProcessor<>))
                {
                    continue;
                }
                Type packetType = implemented.GetGenericArguments()[0];
                if (packetType != typeof(Packet))
                {
                    types.Add(packetType);
                }
            }
        }
        return types;
    }
}

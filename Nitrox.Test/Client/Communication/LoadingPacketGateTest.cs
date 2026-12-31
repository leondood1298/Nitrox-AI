using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using static NitroxClient.Communication.LoadingPacketGate;

namespace Nitrox.Test.Client.Communication;

/// <summary>
///     Packets that arrive before the game is in the multiplayer world: held and replayed in order, dropped, or let
///     through.
/// </summary>
[TestClass]
public sealed class LoadingPacketGateTest
{
    [TestMethod]
    public void BeforeJoiningOnlyTheSessionsPacketsPass()
    {
        LoadingPacketGate gate = new();

        gate.Admit(new PlayerKicked("bye")).Should().BeTrue();
        gate.Admit(new EntityDestroyed(new NitroxId())).Should().BeFalse();
        gate.HeldCount.Should().Be(0, "the snapshot gathered later already has what happened before the game asked to join");
    }

    [TestMethod]
    public void PacketsArrivingWhileTheReplayRunsOverFramesComeAfterTheHeldOnes()
    {
        LoadingPacketGate gate = new();
        gate.OnJoinRequested();
        EntityDestroyed first = new(new NitroxId());
        EntityDestroyed second = new(new NitroxId());
        EntityDestroyed arrivedDuringReplay = new(new NitroxId());
        gate.Admit(first);
        gate.Admit(second);
        List<Packet> replayed = [];

        gate.TryTakeHeld(out Packet packet).Should().BeTrue();
        replayed.Add(packet);
        // The next frame: a new packet arrives before the replay goes on
        gate.Admit(arrivedDuringReplay).Should().BeFalse("it must wait behind the packets not replayed yet");
        while (gate.TryTakeHeld(out packet))
        {
            replayed.Add(packet);
        }
        gate.FinishLoading();

        replayed.Should().Equal(first, second, arrivedDuringReplay);
        gate.Admit(new EntityDestroyed(new NitroxId())).Should().BeTrue();
    }

    [TestMethod]
    public void PassingThingsAreDroppedWhileLoading()
    {
        LoadingPacketGate gate = new();
        gate.OnJoinRequested();

        gate.Admit(new PlayerMovement((SessionId)2, NitroxVector3.Zero, NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxQuaternion.Identity)).Should().BeFalse();

        gate.HeldCount.Should().Be(0);
        PolicyOf(typeof(PlayerStats)).Should().Be(Policy.DROP);
        PolicyOf(typeof(FMODAssetPacket)).Should().Be(Policy.DROP);
    }

    [TestMethod]
    [DataRow(typeof(InitialPlayerSync), Policy.IMMEDIATE)]
    [DataRow(typeof(JoinQueueInfo), Policy.IMMEDIATE)]
    [DataRow(typeof(ServerStopped), Policy.IMMEDIATE)]
    // A loading player is never put into the sleep screen, nor warned of a hit on a Cyclops it is not aboard
    [DataRow(typeof(SleepStatusUpdate), Policy.DROP)]
    [DataRow(typeof(SleepComplete), Policy.DROP)]
    [DataRow(typeof(CyclopsDamaged), Policy.DROP)]
    [DataRow(typeof(UpdateBase), Policy.HOLD)]
    [DataRow(typeof(EntityReparented), Policy.HOLD)]
    [DataRow(typeof(PlayerJoinedMultiplayerSession), Policy.HOLD)]
    [DataRow(typeof(Disconnect), Policy.HOLD)]
    public void WorldChangesAreHeldAndOnlyTheSnapshotsPacketsPass(Type packetType, Policy expected)
    {
        PolicyOf(packetType).Should().Be(expected);
    }
}

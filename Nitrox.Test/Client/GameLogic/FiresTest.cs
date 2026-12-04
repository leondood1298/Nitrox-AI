using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.Helpers;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public class FiresTest
{
    [TestMethod]
    public void ForgetPlayer_PlayerLeftWhileSpraying_OnlyTheOthersKeepDousing()
    {
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        IMultiplayerSession session = Substitute.For<IMultiplayerSession>();
        ThrottledPacketSender throttledPacketSender = new(packetSender);
        Fires fires = new(packetSender, new LocalPlayer(session, packetSender, throttledPacketSender), throttledPacketSender, new SimulationOwnership(session, packetSender));
        NitroxId fireId = new();
        NitroxId otherFireId = new();
        fires.SetRemoteDouseRate(fireId, (SessionId)2, 4f);
        fires.SetRemoteDouseRate(fireId, (SessionId)3, 1.5f);
        fires.SetRemoteDouseRate(otherFireId, (SessionId)2, 4f);

        fires.ForgetPlayer((SessionId)2);

        fires.GetRemoteDouseRate(fireId).Should().Be(1.5f);
        fires.GetRemoteDouseRate(otherFireId).Should().Be(0f);
    }
}

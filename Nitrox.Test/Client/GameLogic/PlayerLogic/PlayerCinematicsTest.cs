using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.MultiplayerSession;
using NitroxClient.Helpers;
using NSubstitute;

namespace NitroxClient.GameLogic.PlayerLogic;

[TestClass]
public sealed class PlayerCinematicsTest
{
    [TestMethod]
    public void AClientWhoseSessionEndedKeepsItsIntroModeLocally()
    {
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        IMultiplayerSession session = Substitute.For<IMultiplayerSession>();
        session.CurrentState.CurrentStage.Returns(MultiplayerSessionConnectionStage.DISCONNECTED);
        LocalPlayer localPlayer = new(session, packetSender, new ThrottledPacketSender(packetSender));
        PlayerCinematics cinematics = new(packetSender, localPlayer, new PlayerManager(null!, null!, null!), session);

        cinematics.SetLocalIntroCinematicMode(IntroCinematicMode.COMPLETED);

        Assert.AreEqual(IntroCinematicMode.COMPLETED, localPlayer.IntroCinematicMode);
        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());
    }
}

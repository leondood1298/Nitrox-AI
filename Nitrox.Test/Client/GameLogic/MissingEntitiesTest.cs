using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public class MissingEntitiesTest
{
    private readonly NitroxId id = new();
    private readonly IPacketSender packetSender = Substitute.For<IPacketSender>();
    private readonly MissingEntities missingEntities;

    public MissingEntitiesTest()
    {
        IMultiplayerSession multiplayerSession = Substitute.For<IMultiplayerSession>();
        multiplayerSession.Reservation.Returns(new MultiplayerSessionReservation((SessionId)(ushort)1));
        missingEntities = new MissingEntities(new SimulationOwnership(multiplayerSession, packetSender));
    }

    [TestMethod]
    public void MovedWithoutObject_StillMissingAfterTheWait_AskedOncePerInterval()
    {
        missingEntities.MovedWithoutObject(id, 10f, true);
        missingEntities.MovedWithoutObject(id, 10.5f, true);
        Asked().Should().Be(0);

        missingEntities.MovedWithoutObject(id, 11f, true);
        missingEntities.MovedWithoutObject(id, 12f, true);
        Asked().Should().Be(1);

        missingEntities.MovedWithoutObject(id, 16f, true);
        Asked().Should().Be(2);
    }

    [TestMethod]
    public void MovedWithoutObject_FoundOrSpawning_NotAsked()
    {
        missingEntities.MovedWithoutObject(id, 10f, true);
        missingEntities.Found(id);
        missingEntities.MovedWithoutObject(id, 11f, true);
        missingEntities.MovedWithoutObject(id, 11.5f, false);
        Asked().Should().Be(0);

        missingEntities.MovedWithoutObject(id, 12f, true);
        Asked().Should().Be(1);
    }

    private int Asked() => packetSender.ReceivedCalls().Count(call => call.GetArguments()[0] is SimulationOwnershipRelease release && release.Id == id);
}

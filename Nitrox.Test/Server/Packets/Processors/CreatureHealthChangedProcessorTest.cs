using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class CreatureHealthChangedProcessorTest
{
    [TestMethod]
    public void IsReportFromSimulatingPlayer_SenderHoldsLock_ReturnsTrue()
    {
        Player sender = CreatePlayer(1, 1);

        CreatureHealthChangedProcessor.IsReportFromSimulatingPlayer(new CreatureHealthChanged(new NitroxId(), 2500f, 0f), sender, sender).Should().BeTrue();
    }

    [TestMethod]
    public void IsReportFromSimulatingPlayer_OtherPlayerHoldsLock_ReturnsFalse()
    {
        CreatureHealthChangedProcessor.IsReportFromSimulatingPlayer(new CreatureHealthChanged(new NitroxId(), 2500f, 0f), CreatePlayer(2, 2), CreatePlayer(1, 1)).Should().BeFalse();
    }

    [TestMethod]
    public void IsReportFromSimulatingPlayer_NobodyHoldsLock_ReturnsFalse()
    {
        CreatureHealthChangedProcessor.IsReportFromSimulatingPlayer(new CreatureHealthChanged(new NitroxId(), 2500f, 0f), null, CreatePlayer(1, 1)).Should().BeFalse();
    }

    [TestMethod]
    public void IsReportFromSimulatingPlayer_SamePeerInAnotherSession_ReturnsFalse()
    {
        // Player == compares PeerId: a reconnected player must not pass for its previous session
        CreatureHealthChangedProcessor.IsReportFromSimulatingPlayer(new CreatureHealthChanged(new NitroxId(), 2500f, 0f), CreatePlayer(1, 1), CreatePlayer(1, 2)).Should().BeFalse();
    }

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(float.NaN, 0f)]
    [DataRow(float.PositiveInfinity, 0f)]
    [DataRow(100f, -1f)]
    [DataRow(100f, float.NaN)]
    [DataRow(100f, float.PositiveInfinity)]
    public void IsReportFromSimulatingPlayer_InvalidHealth_ReturnsFalse(float health, float tempDamage)
    {
        Player sender = CreatePlayer(1, 1);

        CreatureHealthChangedProcessor.IsReportFromSimulatingPlayer(new CreatureHealthChanged(new NitroxId(), health, tempDamage), sender, sender).Should().BeFalse();
    }

    private static Player CreatePlayer(ushort peerId, ushort sessionId)
    {
        return new Player(peerId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), Optional.Empty, Perms.PLAYER,
                          new PlayerStatsData(100, 100, 100, 100, 100, 0), SubnauticaGameMode.SURVIVAL, [], [], new Dictionary<string, NitroxId>(), new Dictionary<string, float>(),
                          new Dictionary<string, PingInstancePreference>(), [], false, true);
    }
}

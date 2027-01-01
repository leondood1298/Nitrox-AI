using System.Threading.Tasks;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class PlayerPingCreatedProcessorTest
{
    [TestMethod]
    public async Task APingIsRelayedAsComingFromItsSenderWithBoundedTexts()
    {
        TwoPlayerScenario scenario = new();
        PlayerPingCreated sent = new((SessionId)700, null!, new string('x', 10_000), new NitroxVector3(1, 2, 3), new NitroxId());

        await new PlayerPingCreatedProcessor(new PlayerPingLimiter(new FakeTimeProvider())).Process(scenario.Context(scenario.PlayerA), sent);

        PlayerPingCreated relayed = scenario.SentToOthersOf<PlayerPingCreated>(scenario.PlayerA).Single();
        Assert.AreEqual(scenario.PlayerA.SessionId, relayed.SessionId);
        Assert.AreEqual(string.Empty, relayed.TargetTechType);
        Assert.AreEqual(PlayerPingCreatedProcessor.MAX_TEXT_LENGTH, relayed.TargetName.Length);
        Assert.AreEqual(sent.Position, relayed.Position);
        Assert.AreEqual(sent.PingId, relayed.PingId);
    }
}

using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.GameLogic;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class CreatureHealthChangedProcessorTest
{
    private ServerScenarioFixture scenario;
    private CreatureHealthChangedProcessor processor;
    private WorldEntity reaper;

    [TestInitialize]
    public void Init()
    {
        ConnectedPlayers players = new();
        scenario = new ServerScenarioFixture(players);
        processor = new CreatureHealthChangedProcessor(scenario.Ownership, players.PlayerManager, scenario.EntityRegistry, NullLogger<CreatureHealthChangedProcessor>.Instance);
        reaper = new WorldEntity(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("ReaperLeviathan"), 0, "reaper", true, new NitroxId(), null);
        scenario.EntityRegistry.AddEntity(reaper);
        scenario.PlayerB.AddCells([reaper.AbsoluteEntityCell]);
        scenario.Ownership.TryAcquire(reaper.Id, scenario.PlayerA, SimulationLockType.TRANSIENT);
    }

    [TestMethod]
    public async Task Process_SenderSimulatesCreature_KeepsHealthAndTellsPlayersWhoSeeIt()
    {
        await processor.Process(scenario.Context(scenario.PlayerA), new CreatureHealthChanged(reaper.Id, 2500f, 0f));

        reaper.Metadata.Should().BeOfType<CreatureInfectionMetadata>().Which.Health.Should().Be(2500f);
        scenario.SentTo<CreatureHealthChanged>(scenario.PlayerB).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Process_SenderDoesNotSimulateCreature_DropsReport()
    {
        await processor.Process(scenario.Context(scenario.PlayerB), new CreatureHealthChanged(reaper.Id, 2500f, 0f));

        reaper.Metadata.Should().BeNull();
        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(float.NaN, 0f)]
    [DataRow(float.PositiveInfinity, 0f)]
    [DataRow(100f, -1f)]
    [DataRow(100f, float.NaN)]
    [DataRow(100f, float.PositiveInfinity)]
    public async Task Process_InvalidHealth_DropsReport(float health, float tempDamage)
    {
        await processor.Process(scenario.Context(scenario.PlayerA), new CreatureHealthChanged(reaper.Id, health, tempDamage));

        reaper.Metadata.Should().BeNull();
        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }
}

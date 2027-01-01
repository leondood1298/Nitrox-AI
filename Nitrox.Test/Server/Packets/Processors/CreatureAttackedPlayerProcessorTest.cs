using System.Threading.Tasks;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.GameLogic;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class CreatureAttackedPlayerProcessorTest
{
    private readonly NitroxId creatureId = new();
    private ServerScenarioFixture scenario;
    private CreatureAttackedPlayerProcessor processor;

    [TestInitialize]
    public void Init()
    {
        ConnectedPlayers players = new();
        scenario = new ServerScenarioFixture(players);
        processor = new CreatureAttackedPlayerProcessor(scenario.PacketSender, players.PlayerManager, scenario.Ownership);
        scenario.Ownership.TryAcquire(creatureId, scenario.PlayerA, SimulationLockType.TRANSIENT);
    }

    [TestMethod]
    public async Task Process_SenderSimulatesCreature_TellsTheBittenPlayer()
    {
        CreatureAttackedPlayer attack = CreateAttack(scenario.PlayerB.SessionId, 30f);

        await processor.Process(scenario.Context(scenario.PlayerA), attack);

        scenario.SentTo<CreatureAttackedPlayer>(scenario.PlayerB).Should().ContainSingle().Which.Should().BeSameAs(attack);
    }

    [TestMethod]
    public async Task Process_SenderDoesNotSimulateCreature_DropsAttack()
    {
        // Otherwise any player could hurt any other by naming a creature
        await processor.Process(scenario.Context(scenario.PlayerB), CreateAttack(scenario.PlayerA.SessionId, 30f));

        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    public async Task Process_TargetIsTheSender_DropsAttack()
    {
        // A hit on the simulating player is applied by their own game; passing it back would count it twice
        await processor.Process(scenario.Context(scenario.PlayerA), CreateAttack(scenario.PlayerA.SessionId, 30f));

        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(-30f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public async Task Process_DamageIsNotAPositiveNumber_DropsAttack(float damage)
    {
        await processor.Process(scenario.Context(scenario.PlayerA), CreateAttack(scenario.PlayerB.SessionId, damage));

        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    private CreatureAttackedPlayer CreateAttack(SessionId target, float damage) => new(creatureId, target, damage, DamageType.Normal);
}

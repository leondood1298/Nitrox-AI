using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.GameLogic;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class DamageActionProcessorTest
{
    private readonly NitroxId targetId = new();
    private readonly ServerScenarioFixture scenario = new();
    private DamageActionProcessor processor;
    private Player attacker;
    private Player simulatingPlayer;

    [TestInitialize]
    public void Init()
    {
        processor = new DamageActionProcessor(scenario.Ownership, scenario.EntityRegistry, NullLogger<DamageActionProcessor>.Instance);
        attacker = scenario.PlayerA;
        simulatingPlayer = scenario.PlayerB;
    }

    [TestMethod]
    [DataRow(SimulationLockType.TRANSIENT, 0)]
    [DataRow(SimulationLockType.EXCLUSIVE, 0)]
    // Sent on by a player who no longer simulates the target
    [DataRow(SimulationLockType.TRANSIENT, 1)]
    public async Task Process_CreatureSimulatedByAnotherPlayer_SendsHitOnlyToSimulatingPlayer(SimulationLockType lockType, int hops)
    {
        scenario.EntityRegistry.AddOrUpdate(new WorldEntity(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Peeper"), 0, "classId", true, targetId, null));
        scenario.Ownership.TryAcquire(targetId, simulatingPlayer, lockType);
        DamageAction hit = CreateHit(25f, 0f, hops);

        await processor.Process(scenario.Context(attacker), hit);

        scenario.SentTo<DamageAction>(simulatingPlayer).Should().ContainSingle().Which.Should().BeSameAs(hit);
        scenario.PacketSender.ReceivedCalls().Should().ContainSingle();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Process_SenderOrNobodySimulatesCreature_SendsHitBackToSender(bool senderSimulates)
    {
        if (senderSimulates)
        {
            scenario.Ownership.TryAcquire(targetId, attacker, SimulationLockType.TRANSIENT);
        }

        await processor.Process(scenario.Context(attacker), CreateHit(25f, 0f, 0));

        scenario.SentTo<DamageAction>(attacker).Should().ContainSingle();
        scenario.PacketSender.ReceivedCalls().Should().ContainSingle();
    }

    [TestMethod]
    public async Task Process_ReroutedHitWithoutSimulatingPlayer_DropsHit()
    {
        await processor.Process(scenario.Context(attacker), CreateHit(25f, 0f, 1));

        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(0f, 0f, 0)]
    [DataRow(-25f, 0f, 0)]
    [DataRow(float.NaN, 0f, 0)]
    [DataRow(float.PositiveInfinity, 0f, 0)]
    [DataRow(DamageActionProcessor.MAX_DAMAGE * 2f, 0f, 0)]
    [DataRow(25f, float.NaN, 0)]
    [DataRow(25f, DamageActionProcessor.MAX_LOCAL_DISTANCE * 2f, 0)]
    [DataRow(25f, 0f, DamageAction.MAX_HOPS + 1)]
    public async Task Process_ValuesOutOfRange_DropsHit(float damage, float localX, int hops)
    {
        scenario.Ownership.TryAcquire(targetId, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(scenario.Context(attacker), CreateHit(damage, localX, hops));

        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    public async Task Process_TargetIsAnItemInAnInventory_DropsHit()
    {
        scenario.EntityRegistry.AddOrUpdate(new InventoryItemEntity(targetId, "classId", new NitroxTechType("Peeper"), null, new NitroxId(), []));
        scenario.Ownership.TryAcquire(targetId, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(scenario.Context(attacker), CreateHit(25f, 0f, 0));

        scenario.PacketSender.ReceivedCalls().Should().BeEmpty();
    }

    private DamageAction CreateHit(float damage, float localX, int hops) => new(targetId, damage, DamageType.Normal, new NitroxVector3(localX, 0f, 0f), Optional.Empty, (byte)hops, false);
}

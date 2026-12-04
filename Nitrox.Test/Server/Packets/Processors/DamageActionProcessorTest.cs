using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class DamageActionProcessorTest
{
    private RecordingPacketSender packetSender;
    private SimulationOwnershipData simulationOwnershipData;
    private EntityRegistry entityRegistry;
    private DamageActionProcessor processor;
    private Player attacker;
    private Player simulatingPlayer;
    private AuthProcessorContext context;

    [TestInitialize]
    public void Init()
    {
        packetSender = new RecordingPacketSender();
        simulationOwnershipData = new SimulationOwnershipData();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        processor = new DamageActionProcessor(simulationOwnershipData, entityRegistry, NullLogger<DamageActionProcessor>.Instance);
        attacker = CreatePlayer(1);
        simulatingPlayer = CreatePlayer(2);
        context = new AuthProcessorContext(attacker, packetSender);
    }

    [TestMethod]
    public async Task Process_CreatureSimulatedByAnotherPlayer_SendsHitToSimulatingPlayer()
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, simulatingPlayer, SimulationLockType.TRANSIENT);
        DamageAction hit = CreateHit(creatureId, 25f, 0);

        await processor.Process(context, hit);

        packetSender.Sent.Should().ContainSingle();
        packetSender.Sent[0].SessionId.Should().Be(simulatingPlayer.SessionId);
        packetSender.Sent[0].Packet.Should().BeSameAs(hit);
    }

    [TestMethod]
    public async Task Process_ExclusiveLockHolder_ReceivesHit()
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, simulatingPlayer, SimulationLockType.EXCLUSIVE);

        await processor.Process(context, CreateHit(creatureId, 25f, 0));

        packetSender.Sent.Should().ContainSingle().Which.SessionId.Should().Be(simulatingPlayer.SessionId);
    }

    [TestMethod]
    public async Task Process_NobodySimulatesCreature_SendsHitBackToSender()
    {
        await processor.Process(context, CreateHit(new NitroxId(), 25f, 0));

        packetSender.Sent.Should().ContainSingle().Which.SessionId.Should().Be(attacker.SessionId);
    }

    [TestMethod]
    public async Task Process_SenderSimulatesCreature_SendsHitBackToSender()
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, attacker, SimulationLockType.TRANSIENT);

        await processor.Process(context, CreateHit(creatureId, 25f, 0));

        packetSender.Sent.Should().ContainSingle().Which.SessionId.Should().Be(attacker.SessionId);
    }

    [TestMethod]
    public async Task Process_ReroutedHitWithSimulatingPlayer_SendsHitToSimulatingPlayer()
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(context, CreateHit(creatureId, 25f, 1));

        packetSender.Sent.Should().ContainSingle().Which.SessionId.Should().Be(simulatingPlayer.SessionId);
    }

    [TestMethod]
    public async Task Process_ReroutedHitWithoutSimulatingPlayer_DropsHit()
    {
        await processor.Process(context, CreateHit(new NitroxId(), 25f, 1));

        packetSender.Sent.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Process_TooManyHops_DropsHit()
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(context, CreateHit(creatureId, 25f, DamageAction.MAX_HOPS + 1));

        packetSender.Sent.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(-25f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public async Task Process_InvalidDamage_DropsHit(float damage)
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(context, CreateHit(creatureId, damage, 0));

        packetSender.Sent.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(DamageActionProcessor.MAX_DAMAGE * 2f, 0f)]
    [DataRow(25f, float.NaN)]
    [DataRow(25f, DamageActionProcessor.MAX_LOCAL_DISTANCE * 2f)]
    public async Task Process_ValuesOutOfRange_DropsHit(float damage, float localX)
    {
        NitroxId creatureId = new();
        simulationOwnershipData.TryAcquire(creatureId, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(context, new DamageAction(creatureId, damage, DamageType.Normal, new NitroxVector3(localX, 0f, 0f), Optional.Empty, 0, false));

        packetSender.Sent.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Process_TargetIsAnItemInAnInventory_DropsHit()
    {
        InventoryItemEntity item = new(new NitroxId(), "classId", new NitroxTechType("Peeper"), null, new NitroxId(), []);
        entityRegistry.AddOrUpdate(item);
        simulationOwnershipData.TryAcquire(item.Id, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(context, CreateHit(item.Id, 25f, 0));

        packetSender.Sent.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Process_TargetIsAKnownCreature_SendsHitToSimulatingPlayer()
    {
        WorldEntity peeper = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Peeper"), 0, "classId", true, new NitroxId(), null);
        entityRegistry.AddOrUpdate(peeper);
        simulationOwnershipData.TryAcquire(peeper.Id, simulatingPlayer, SimulationLockType.TRANSIENT);

        await processor.Process(context, CreateHit(peeper.Id, 25f, 0));

        packetSender.Sent.Should().ContainSingle().Which.SessionId.Should().Be(simulatingPlayer.SessionId);
    }

    private static DamageAction CreateHit(NitroxId creatureId, float damage, int hops)
    {
        return new DamageAction(creatureId, damage, DamageType.Normal, NitroxVector3.Zero, Optional.Empty, (byte)hops, false);
    }

    private static Player CreatePlayer(ushort sessionId)
    {
        return new Player(sessionId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), Optional.Empty, Perms.PLAYER,
                          new PlayerStatsData(100, 100, 100, 100, 100, 0), SubnauticaGameMode.SURVIVAL, [], [], new Dictionary<string, NitroxId>(), new Dictionary<string, float>(),
                          new Dictionary<string, PingInstancePreference>(), [], false, true);
    }

    private sealed class RecordingPacketSender : IPacketSender
    {
        public List<(Packet Packet, SessionId SessionId)> Sent { get; } = [];

        public ValueTask SendPacketAsync<T>(T packet, SessionId sessionId) where T : Packet
        {
            Sent.Add((packet, sessionId));
            return ValueTask.CompletedTask;
        }

        public ValueTask SendPacketToAllAsync<T>(T packet) where T : Packet => throw new AssertFailedException("A hit must only reach one player");

        public ValueTask SendPacketToOthersAsync<T>(T packet, SessionId excludedSessionId) where T : Packet => throw new AssertFailedException("A hit must only reach one player");
    }
}

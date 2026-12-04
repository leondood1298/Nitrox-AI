using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class FireRegrowthProcessorTest
{
    private readonly ConnectedPlayers players = new();
    private readonly IPacketSender packetSender = Substitute.For<IPacketSender>();
    private readonly SimulationOwnershipData ownership = new();
    private EntityRegistry entityRegistry;
    private FireRegrowthProcessor processor;
    private CyclopsFireEntity fire;

    [TestInitialize]
    public void Init()
    {
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        processor = new FireRegrowthProcessor(ownership, entityRegistry, NullLogger<FireRegrowthProcessor>.Instance);
        fire = new CyclopsFireEntity(CyclopsRooms.EngineRoom, 0, new NitroxId(), new NitroxId());
        fire.Metadata = new FireMetadata(4.4f);
        entityRegistry.AddEntity(fire);
    }

    public static IEnumerable<object[]> Senders =>
    [
        [true, 30f],
        [false, 4.4f]
    ];

    [TestMethod]
    [DynamicData(nameof(Senders))]
    public async Task Process_ReportOfTheCyclopsSimulator_IsKeptAndNotPassedOn(bool senderSimulatesCyclops, float storedHealth)
    {
        Player simulator = players.Connect("Simulator");
        Player passenger = players.Connect("Passenger");
        ownership.TryAcquire(fire.ParentId, simulator, SimulationLockType.EXCLUSIVE).Should().BeTrue();

        Player sender = senderSimulatesCyclops ? simulator : passenger;
        await processor.Process(new AuthProcessorContext(sender, packetSender), new FireRegrowth(fire.Id, 30f));

        fire.Metadata.Should().BeOfType<FireMetadata>().Which.Health.Should().Be(storedHealth);
        packetSender.ReceivedCalls().Should().BeEmpty("every client grows its copy itself");
    }

    [TestMethod]
    public async Task Process_FireAlreadyPutOut_IsIgnored()
    {
        Player simulator = players.Connect("Simulator");

        await processor.Process(new AuthProcessorContext(simulator, packetSender), new FireRegrowth(new NitroxId(), 30f));

        entityRegistry.TryGetEntityById(fire.Id, out Entity _).Should().BeTrue();
    }
}

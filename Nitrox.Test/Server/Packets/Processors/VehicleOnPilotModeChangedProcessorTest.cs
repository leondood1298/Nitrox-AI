using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class VehicleOnPilotModeChangedProcessorTest
{
    private EntityRegistry entityRegistry;
    private FakeTimeProvider time;
    private VehicleDockingTimes dockingTimes;
    private VehicleOnPilotModeChangedProcessor processor;
    private Player player;
    private IPacketSender packetSender;

    [TestInitialize]
    public void Init()
    {
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        time = new FakeTimeProvider();
        dockingTimes = new VehicleDockingTimes(time);
        processor = new VehicleOnPilotModeChangedProcessor(entityRegistry, dockingTimes, NullLogger<VehicleOnPilotModeChangedProcessor>.Instance);
        player = new ConnectedPlayers().Connect("Pilot");
        packetSender = Substitute.For<IPacketSender>();
    }

    [TestMethod]
    public async Task PilotingAVehicleTheServerHeldDockedTakesItOutOfItsBay()
    {
        MoonpoolEntity bay = AddBay();
        VehicleEntity seamoth = AddDockedVehicle(bay);
        time.Advance(TimeSpan.FromSeconds(30));

        await processor.Process(new AuthProcessorContext(player, packetSender), new VehicleOnPilotModeChanged(seamoth.Id, player.SessionId, true));

        Assert.IsNull(seamoth.ParentId);
        Assert.AreEqual(0, bay.ChildEntities.Count);
        Assert.AreEqual(seamoth.Id, player.PlayerContext.DrivingVehicle);
    }

    [TestMethod]
    public async Task PilotingDuringTheDockingsDrawInKeepsTheVehicleDocked()
    {
        MoonpoolEntity bay = AddBay();
        VehicleEntity seamoth = AddDockedVehicle(bay);
        time.Advance(TimeSpan.FromSeconds(0.5));

        await processor.Process(new AuthProcessorContext(player, packetSender), new VehicleOnPilotModeChanged(seamoth.Id, player.SessionId, true));

        Assert.AreEqual(bay.Id, seamoth.ParentId);
    }

    private MoonpoolEntity AddBay()
    {
        MoonpoolEntity bay = new(new NitroxId(), new NitroxId(), new NitroxInt3(0, 0, 0));
        entityRegistry.AddEntity(bay);
        return bay;
    }

    private VehicleEntity AddDockedVehicle(Entity bay)
    {
        VehicleEntity vehicle = new(null, 0f, new NitroxTransform(), "", false, new NitroxId(), new NitroxTechType("Seamoth"), null);
        entityRegistry.AddEntity(vehicle);
        entityRegistry.ReparentEntity(vehicle, bay);
        dockingTimes.Docked(vehicle.Id);
        return vehicle;
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan duration) => now += duration;
    }
}

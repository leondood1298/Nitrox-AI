using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class VehicleUndockingProcessorTest
{
    private ConnectedPlayers players;
    private EntityRegistry entityRegistry;
    private SimulationOwnershipData simulationOwnershipData;
    private IPacketSender packetSender;
    private VehicleUndockingProcessor processor;
    private Player playerA;
    private Player playerB;

    [TestInitialize]
    public void Init()
    {
        players = new ConnectedPlayers();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        simulationOwnershipData = new SimulationOwnershipData();
        packetSender = Substitute.For<IPacketSender>();
        processor = new VehicleUndockingProcessor(entityRegistry, simulationOwnershipData, new VehicleDockingTimes(TimeProvider.System), NullLogger<VehicleUndockingProcessor>.Instance);
        playerA = players.Connect("PlayerA");
        playerB = players.Connect("PlayerB");
    }

    [TestMethod]
    public async Task UndockingStartTakesTheVehicleOutOfItsBay()
    {
        MoonpoolEntity bay = AddBay();
        VehicleEntity seamoth = AddDockedVehicle(bay, playerA);

        await Send(playerA, new VehicleUndocking(seamoth.Id, bay.Id, playerA.SessionId, true));

        Assert.IsNull(seamoth.ParentId);
        Assert.AreEqual(0, bay.ChildEntities.Count);
    }

    [TestMethod]
    public async Task UndockingEndAloneAlsoTakesTheVehicleOutOfItsBay()
    {
        MoonpoolEntity bay = AddBay();
        VehicleEntity seamoth = AddDockedVehicle(bay, playerA);

        await Send(playerA, new VehicleUndocking(seamoth.Id, bay.Id, playerA.SessionId, false));

        Assert.IsNull(seamoth.ParentId);
        Assert.AreEqual(0, bay.ChildEntities.Count);
        Assert.AreEqual(1, packetSender.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IPacketSender.SendPacketToOthersAsync)));
    }

    [TestMethod]
    public async Task UndockingByAPlayerWhoDoesNotSimulateTheVehicleChangesNothing()
    {
        MoonpoolEntity bay = AddBay();
        VehicleEntity seamoth = AddDockedVehicle(bay, playerA);

        await Send(playerB, new VehicleUndocking(seamoth.Id, bay.Id, playerB.SessionId, true));
        await Send(playerB, new VehicleUndocking(seamoth.Id, bay.Id, playerB.SessionId, false));

        Assert.AreEqual(bay.Id, seamoth.ParentId);
        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());
    }

    [TestMethod]
    public async Task UndockingFromABayTheVehicleIsNotInChangesNothing()
    {
        MoonpoolEntity bay = AddBay();
        VehicleEntity seamoth = AddDockedVehicle(bay, playerA);

        await Send(playerA, new VehicleUndocking(seamoth.Id, AddBay().Id, playerA.SessionId, true));

        Assert.AreEqual(bay.Id, seamoth.ParentId);
        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());
    }

    private MoonpoolEntity AddBay()
    {
        MoonpoolEntity bay = new(new NitroxId(), new NitroxId(), new NitroxInt3(0, 0, 0));
        entityRegistry.AddEntity(bay);
        return bay;
    }

    private VehicleEntity AddDockedVehicle(Entity bay, Player simulatedBy)
    {
        VehicleEntity vehicle = new(null, 0f, new NitroxTransform(), "", false, new NitroxId(), new NitroxTechType("Seamoth"), null);
        entityRegistry.AddEntity(vehicle);
        entityRegistry.ReparentEntity(vehicle, bay);
        Assert.IsTrue(simulationOwnershipData.TryAcquire(vehicle.Id, simulatedBy, SimulationLockType.EXCLUSIVE));
        return vehicle;
    }

    private Task Send(Player sender, VehicleUndocking packet)
    {
        return processor.Process(new AuthProcessorContext(sender, packetSender), packet);
    }
}

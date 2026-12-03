using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Test.Server.GameLogic;
using Nitrox.Test.Server.Helper;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     What the server keeps of a game's report on the world around its vehicles, and the hand-over it makes.
/// </summary>
[TestClass]
public sealed class VehicleSurroundingsReportProcessorTest
{
    [TestMethod]
    public async Task ReportIsKeptForSeamothsAndPrawnSuitsOnlyAndHandsThePrawnToTheSettledReporter()
    {
        ScannerRoomScenarioFixture scenario = new();
        ServerPlayer holder = scenario.PlayerA;
        ServerPlayer reporter = scenario.PlayerB;
        reporter.HasFinishedInitialSync = true;
        VehicleEntity prawn = Vehicle("Exosuit");
        VehicleEntity cyclops = Vehicle("Cyclops");
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(prawn);
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(cyclops);
        Assert.IsTrue(scenario.Ownership.TryAcquire(prawn.Id, holder, SimulationLockType.TRANSIENT));
        NitroxId unknown = new();
        VehicleSurroundingsReportProcessor processor = new(scenario.EntityRegistry, scenario.EntitySimulation);

        await processor.Process(scenario.Context(reporter), new VehicleSurroundingsReport([prawn.Id, cyclops.Id, unknown], []));

        Assert.AreEqual(ReportedSurroundingsState.SETTLED, SimulationSurroundings.GetReportedState(reporter, prawn));
        Assert.IsNull(reporter.ReportedVehicleSurroundings.Get(cyclops.Id), "A Cyclops goes by the distance rule.");
        Assert.IsNull(reporter.ReportedVehicleSurroundings.Get(unknown));
        Assert.AreEqual(reporter, scenario.Ownership.GetPlayerForLock(prawn.Id));
        Assert.AreEqual(reporter.SessionId, scenario.SentToAll<SimulationOwnershipChange>().Single().Entities.Single().SessionId);
    }

    [TestMethod]
    public async Task ReportWithMoreVehiclesThanAnyWorldHasIsNotRead()
    {
        ScannerRoomScenarioFixture scenario = new();
        VehicleEntity prawn = Vehicle("Exosuit");
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(prawn);
        List<NitroxId> ids = [prawn.Id, .. Enumerable.Range(0, VehicleSurroundingsReportProcessor.MAX_VEHICLES_PER_REPORT).Select(_ => new NitroxId())];
        VehicleSurroundingsReportProcessor processor = new(scenario.EntityRegistry, scenario.EntitySimulation);

        await processor.Process(scenario.Context(scenario.PlayerB), new VehicleSurroundingsReport(ids, []));

        Assert.IsNull(scenario.PlayerB.ReportedVehicleSurroundings.Get(prawn.Id));
    }

    [TestMethod]
    public void DestroyedVehicleIsForgotten()
    {
        ScannerRoomScenarioFixture scenario = new(connectedPlayers: new ConnectedPlayers());
        VehicleEntity prawn = Vehicle("Exosuit");
        scenario.PlayerA.ReportedVehicleSurroundings.Set(prawn.Id, true);

        scenario.EntitySimulation.EntityDestroyed(prawn.Id);

        Assert.IsNull(scenario.PlayerA.ReportedVehicleSurroundings.Get(prawn.Id));
    }

    private static VehicleEntity Vehicle(string techType) =>
        new(new NitroxId(), 0f, new NitroxTransform(new NitroxVector3(3000f, -10f, 3000f), NitroxQuaternion.Identity, NitroxVector3.One), $"{techType}-class-id", false,
            new NitroxId(), new NitroxTechType(techType), null);
}

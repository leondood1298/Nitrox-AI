using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Test.Server.GameLogic;

[TestClass]
public sealed class BasePowerManagerTest
{
    private EntityRegistry entityRegistry;
    private SimulationOwnershipData simulationOwnershipData;
    private BasePowerManager manager;
    private ServerPlayer simulator;
    private ServerPlayer otherPlayer;

    [TestInitialize]
    public void Init()
    {
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        simulationOwnershipData = new SimulationOwnershipData();
        manager = new BasePowerManager(simulationOwnershipData, NullLogger<BasePowerManager>.Instance);
        simulator = ServerScenarioFixture.CreatePlayer(1, 1, "Simulator");
        otherPlayer = ServerScenarioFixture.CreatePlayer(2, 2, "Other");
    }

    [TestMethod]
    [DataRow(BasePowerSourceType.SOLAR, 75f)]
    [DataRow(BasePowerSourceType.THERMAL, 250f)]
    [DataRow(BasePowerSourceType.BIOREACTOR, 500f)]
    [DataRow(BasePowerSourceType.NUCLEAR, 2500f)]
    public void StateFromTheSimulatingPlayerIsStored(BasePowerSourceType sourceType, float capacity)
    {
        Entity source = AddSource(sourceType, simulator);

        Assert.IsTrue(manager.TryAccept(simulator, source, new PowerSourceMetadata(capacity / 2, 0f, sourceType), out PowerSourceMetadata accepted));

        Assert.AreEqual(capacity / 2, accepted.Power);
        Assert.AreSame(accepted, source.Metadata);

        Assert.IsTrue(manager.TryAccept(simulator, source, new PowerSourceMetadata(capacity, 0f, sourceType), out accepted));
        Assert.AreEqual(capacity, accepted.Power, "A source can be filled to its capacity.");
    }

    [TestMethod]
    public void StateForASourceNobodySimulatesIsRefused()
    {
        Entity panel = AddSource(BasePowerSourceType.SOLAR, null);

        Assert.IsFalse(manager.TryAccept(simulator, panel, new PowerSourceMetadata(70f, 0f, BasePowerSourceType.SOLAR), out _));

        Assert.IsNull(panel.Metadata);
    }

    [TestMethod]
    public void SourceBuiltAgainUnderTheSameIdIsAcceptedLikeANewOne()
    {
        // Deconstructing a reactor to a ghost and finishing it again keeps its id but sends a new entity.
        Entity reactor = AddSource(BasePowerSourceType.NUCLEAR, simulator);
        Assert.IsTrue(manager.TryAccept(simulator, reactor, new PowerSourceMetadata(900f, 5000f, BasePowerSourceType.NUCLEAR), out _));

        InteriorPieceEntity rebuilt = InteriorPieceEntity.MakeEmpty();
        rebuilt.Id = reactor.Id;
        rebuilt.Metadata = new PowerSourceMetadata(900f, 0f, BasePowerSourceType.NUCLEAR);
        Assert.IsTrue(manager.TryAccept(simulator, rebuilt, new PowerSourceMetadata(905f, 12f, BasePowerSourceType.NUCLEAR), out PowerSourceMetadata accepted));

        Assert.AreEqual(905f, accepted.Power);
        Assert.AreSame(accepted, rebuilt.Metadata);
    }

    [TestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-1f)]
    [DataRow(76f)]
    public void LevelASolarPanelCannotHaveIsRefused(float power)
    {
        Entity panel = AddSource(BasePowerSourceType.SOLAR, simulator);

        Assert.IsFalse(manager.TryAccept(simulator, panel, new PowerSourceMetadata(power, 0f, BasePowerSourceType.SOLAR), out _));

        Assert.IsNull(panel.Metadata);
    }

    [TestMethod]
    public void SmallFloatingPointOvershootIsStoredAsFull()
    {
        Entity panel = AddSource(BasePowerSourceType.SOLAR, simulator);

        Assert.IsTrue(manager.TryAccept(simulator, panel, new PowerSourceMetadata(75.005f, 0f, BasePowerSourceType.SOLAR), out PowerSourceMetadata accepted));

        Assert.AreEqual(75f, accepted.Power);
    }

    [TestMethod]
    [DataRow(BasePowerSourceType.BIOREACTOR, 420f)]
    [DataRow(BasePowerSourceType.NUCLEAR, 12345f)]
    public void ReactorFuelProgressIsStored(BasePowerSourceType sourceType, float fuelConsumed)
    {
        Entity reactor = AddSource(sourceType, simulator);

        Assert.IsTrue(manager.TryAccept(simulator, reactor, new PowerSourceMetadata(100f, fuelConsumed, sourceType), out PowerSourceMetadata accepted));

        Assert.AreEqual(fuelConsumed, accepted.FuelConsumed);
        Assert.AreEqual(fuelConsumed, ((PowerSourceMetadata)reactor.Metadata).FuelConsumed);
    }

    [TestMethod]
    [DataRow(BasePowerSourceType.SOLAR, 1f)]
    [DataRow(BasePowerSourceType.BIOREACTOR, 841f)]
    [DataRow(BasePowerSourceType.NUCLEAR, 20001f)]
    [DataRow(BasePowerSourceType.NUCLEAR, -1f)]
    [DataRow(BasePowerSourceType.NUCLEAR, float.NaN)]
    public void FuelProgressTheSourceCannotHaveIsRefused(BasePowerSourceType sourceType, float fuelConsumed)
    {
        Entity source = AddSource(sourceType, simulator);

        Assert.IsFalse(manager.TryAccept(simulator, source, new PowerSourceMetadata(10f, fuelConsumed, sourceType), out _));
    }

    [TestMethod]
    public void SourceTypeThatDoesNotFitTheEntityIsRefused()
    {
        Entity exteriorModule = AddSource(BasePowerSourceType.SOLAR, simulator);
        Entity bioreactor = AddSource(BasePowerSourceType.BIOREACTOR, simulator);
        bioreactor.Metadata = new PowerSourceMetadata(400f, 0f, BasePowerSourceType.BIOREACTOR);
        // Without a tech type only the stored state says what the source is
        bioreactor.TechType = NitroxTechType.None;
        Entity thermalPlant = AddSource(BasePowerSourceType.THERMAL, simulator);
        thermalPlant.TechType = new NitroxTechType("ThermalPlant");
        Entity withoutTechType = AddSource(BasePowerSourceType.SOLAR, simulator);
        withoutTechType.TechType = NitroxTechType.None;

        Assert.IsFalse(manager.TryAccept(simulator, exteriorModule, new PowerSourceMetadata(10f, 0f, BasePowerSourceType.NUCLEAR), out _));
        Assert.IsFalse(manager.TryAccept(simulator, bioreactor, new PowerSourceMetadata(10f, 0f, BasePowerSourceType.NUCLEAR), out _));
        Assert.IsFalse(manager.TryAccept(simulator, thermalPlant, new PowerSourceMetadata(20f, 0f, BasePowerSourceType.SOLAR), out _));
        Assert.IsFalse(manager.TryAccept(simulator, exteriorModule, new PowerSourceMetadata(0f, 0f, BasePowerSourceType.UNKNOWN), out _));
        Assert.IsTrue(manager.TryAccept(simulator, withoutTechType, new PowerSourceMetadata(20f, 0f, BasePowerSourceType.SOLAR), out _));
    }

    [TestMethod]
    public void LevelUpdateKeepsTheStoredTemperature()
    {
        // The temperature comes from reports any player sends; the simulating player's state must not reset it.
        Entity plant = AddSource(BasePowerSourceType.THERMAL, simulator);
        plant.Metadata = new PowerSourceMetadata(120f, 0f, BasePowerSourceType.THERMAL, 63f);

        Assert.IsTrue(manager.TryAccept(simulator, plant, new PowerSourceMetadata(121f, 0f, BasePowerSourceType.THERMAL), out PowerSourceMetadata accepted));

        Assert.AreEqual(121f, accepted.Power);
        Assert.AreEqual(63f, accepted.Temperature);
    }

    [TestMethod]
    public void FirstLevelUpdateCarriesOverATemperatureStoredOnItsOwn()
    {
        // A newly built plant can get its temperature report before its first level update.
        Entity plant = AddSource(BasePowerSourceType.THERMAL, simulator);
        plant.Metadata = new ThermalPlantMetadata(48f);

        Assert.IsTrue(manager.TryAccept(simulator, plant, new PowerSourceMetadata(5f, 0f, BasePowerSourceType.THERMAL), out PowerSourceMetadata accepted));

        Assert.AreEqual(48f, accepted.Temperature);
    }

    [TestMethod]
    public void TemperatureOnlyRises()
    {
        Entity plant = AddSource(BasePowerSourceType.THERMAL, simulator);
        plant.Metadata = new PowerSourceMetadata(10f, 0f, BasePowerSourceType.THERMAL, 70f);

        Assert.IsFalse(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(70f)));
        Assert.IsFalse(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(55f)));
        Assert.IsFalse(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(float.NaN)));
        Assert.AreEqual(70f, ((PowerSourceMetadata)plant.Metadata).Temperature);
    }

    [TestMethod]
    public void TemperatureForAPlantWithoutPowerStateIsStoredOnItsOwn()
    {
        Entity plant = AddSource(BasePowerSourceType.THERMAL, simulator);

        Assert.IsFalse(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(float.NaN)));
        Assert.IsFalse(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(float.PositiveInfinity)));
        Assert.IsNull(plant.Metadata);

        Assert.IsTrue(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(250f)));
        Assert.AreEqual(BasePowerManager.MAX_THERMAL_TEMPERATURE, ((ThermalPlantMetadata)plant.Metadata).Temperature);

        plant.Metadata = new ThermalPlantMetadata(48f);
        Assert.IsFalse(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(48f)));
        Assert.IsTrue(manager.TryApplyTemperature(plant, new ThermalPlantMetadata(49f)));
        Assert.AreEqual(49f, ((ThermalPlantMetadata)plant.Metadata).Temperature);
    }

    [TestMethod]
    public void RefusedSenderOfASourceWithoutStoredStateGetsNothing()
    {
        Entity panel = AddSource(BasePowerSourceType.SOLAR, simulator);

        MetadataUpdateResult result = manager.AcceptState(otherPlayer, panel, new PowerSourceMetadata(70f, 0f, BasePowerSourceType.SOLAR));

        Assert.AreEqual(MetadataUpdateOutcome.REJECT, result.Outcome);
    }

    [TestMethod]
    public void ConsumptionFromASourceNobodySimulatesIsTakenFromTheStoredState()
    {
        Entity plant = AddSource(BasePowerSourceType.THERMAL, null);
        plant.Metadata = new PowerSourceMetadata(30f, 0f, BasePowerSourceType.THERMAL, 61f);

        Assert.AreEqual(ConsumptionRoute.APPLIED_BY_SERVER, manager.RouteConsumption(otherPlayer, plant, 10f, out ServerPlayer routedTo, out PowerSourceMetadata accepted));
        Assert.IsNull(routedTo);
        Assert.AreEqual(20f, accepted.Power);
        Assert.AreEqual(61f, accepted.Temperature);
        Assert.AreSame(accepted, plant.Metadata);

        Assert.AreEqual(ConsumptionRoute.APPLIED_BY_SERVER, manager.RouteConsumption(otherPlayer, plant, 500f, out _, out accepted));
        Assert.AreEqual(0f, accepted.Power, "A source cannot go below empty.");
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(-3f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(2500.5f)]
    public void ConsumptionOfAnImpossibleAmountIsRefused(float amount)
    {
        Entity reactor = AddSource(BasePowerSourceType.NUCLEAR, null);
        reactor.Metadata = new PowerSourceMetadata(900f, 0f, BasePowerSourceType.NUCLEAR);

        Assert.AreEqual(ConsumptionRoute.REJECTED, manager.RouteConsumption(otherPlayer, reactor, amount, out _, out _));
        Assert.AreEqual(900f, ((PowerSourceMetadata)reactor.Metadata).Power);
    }

    [TestMethod]
    public void ConsumptionFromSomethingThatIsNoPowerSourceIsRefused()
    {
        Entity withoutState = AddSource(BasePowerSourceType.SOLAR, null);
        WorldEntity vehicle = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Seamoth"), 0, "seamoth-class-id", false, new NitroxId(), null);

        Assert.AreEqual(ConsumptionRoute.REJECTED, manager.RouteConsumption(otherPlayer, withoutState, 5f, out _, out _));
        Assert.AreEqual(ConsumptionRoute.REJECTED, manager.RouteConsumption(otherPlayer, vehicle, 5f, out _, out _));
    }

    [TestMethod]
    public void ConsumptionFromABasePieceThatIsNoPowerSourceIsNotPassedToItsSimulatingPlayer()
    {
        // That player would find no power source on it and give its simulation up.
        Entity locker = AddLocker(simulator);

        Assert.AreEqual(ConsumptionRoute.REJECTED, manager.RouteConsumption(otherPlayer, locker, 5f, out _, out _));
    }

    [TestMethod]
    public void ConsumptionFromASourceThatHasNotReportedYetIsPassedToItsSimulatingPlayer()
    {
        Entity justBuilt = AddSource(BasePowerSourceType.NUCLEAR, simulator);

        Assert.AreEqual(ConsumptionRoute.FORWARD_TO_SIMULATOR, manager.RouteConsumption(otherPlayer, justBuilt, 5f, out ServerPlayer routedTo, out _));
        Assert.AreSame(simulator, routedTo);
    }

    [TestMethod]
    public void TemperatureReportForSomethingThatIsNoThermalPlantIsRefused()
    {
        // Any player may report a temperature. It must not take the place of what another entity holds.
        Entity locker = AddLocker(simulator);
        Entity panel = AddSource(BasePowerSourceType.SOLAR, simulator);
        PowerSourceMetadata panelState = new(40f, 0f, BasePowerSourceType.SOLAR);
        panel.Metadata = panelState;
        Entity reactor = AddSource(BasePowerSourceType.NUCLEAR, simulator);
        WorldEntity vehicle = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Seamoth"), 0, "seamoth-class-id", false, new NitroxId(), null);
        CyclopsMetadata vehicleState = new(false, false, false, false, 0, 100f, false);
        vehicle.Metadata = vehicleState;

        Assert.IsFalse(manager.TryApplyTemperature(locker, new ThermalPlantMetadata(50f)));
        Assert.IsFalse(manager.TryApplyTemperature(panel, new ThermalPlantMetadata(50f)));
        Assert.IsFalse(manager.TryApplyTemperature(reactor, new ThermalPlantMetadata(50f)));
        Assert.IsFalse(manager.TryApplyTemperature(vehicle, new ThermalPlantMetadata(50f)));

        Assert.IsNull(locker.Metadata);
        Assert.AreSame(panelState, panel.Metadata);
        Assert.IsNull(reactor.Metadata);
        Assert.AreSame(vehicleState, vehicle.Metadata);
    }

    [TestMethod]
    public void ALifepodCellTakesNoOtherSourceTypeAndNoOtherEntityTakesTheCellType()
    {
        Entity cell = AddCell(simulator);
        Entity panel = AddSource(BasePowerSourceType.SOLAR, simulator);

        Assert.IsFalse(manager.TryAccept(simulator, cell, new PowerSourceMetadata(10f, 0f, BasePowerSourceType.SOLAR), out _));
        Assert.IsFalse(manager.TryAccept(simulator, panel, new PowerSourceMetadata(10f, 0f, BasePowerSourceType.ESCAPE_POD), out _));
        Assert.IsNull(cell.Metadata);
        Assert.IsNull(panel.Metadata);
    }

    [TestMethod]
    public void ALifepodCellLevelAboveTheBoundIsRefused()
    {
        // The bound only refuses garbage; the real capacity is prefab data the server does not know.
        Entity cell = AddCell(simulator);
        BasePowerSourceTypes.TryGetMaxPower(BasePowerSourceType.ESCAPE_POD, out float bound);

        Assert.IsFalse(manager.TryAccept(simulator, cell, new PowerSourceMetadata(bound * 2, 0f, BasePowerSourceType.ESCAPE_POD), out _));
    }

    [TestMethod]
    public void ADrawFromALifepodCellGoesToItsSimulatingPlayerAlsoBeforeItsFirstReport()
    {
        // A cell is known as a power source by its entity until its level was reported.
        Entity cell = AddCell(simulator);

        ConsumptionRoute route = manager.RouteConsumption(otherPlayer, cell, 5f, out ServerPlayer forwardTo, out PowerSourceMetadata accepted);

        Assert.AreEqual(ConsumptionRoute.FORWARD_TO_SIMULATOR, route);
        Assert.AreSame(simulator, forwardTo);
        Assert.IsNull(accepted);
    }

    private Entity AddCell(ServerPlayer simulatedBy)
    {
        return Add(new EscapePodPowerCellEntity(new NitroxId(), 0, new NitroxId()), simulatedBy);
    }

    private Entity AddSource(BasePowerSourceType sourceType, ServerPlayer simulatedBy)
    {
        Entity source;
        if (sourceType is BasePowerSourceType.SOLAR or BasePowerSourceType.THERMAL)
        {
            source = ModuleEntity.MakeEmpty();
        }
        else
        {
            source = InteriorPieceEntity.MakeEmpty();
        }
        source.TechType = new NitroxTechType(sourceType switch
        {
            BasePowerSourceType.SOLAR => "SolarPanel",
            BasePowerSourceType.THERMAL => "ThermalPlant",
            BasePowerSourceType.BIOREACTOR => "BaseBioReactor",
            _ => "BaseNuclearReactor"
        });
        return Add(source, simulatedBy);
    }

    private Entity Add(Entity entity, ServerPlayer simulatedBy)
    {
        entity.Id = new NitroxId();
        entityRegistry.AddEntity(entity);
        if (simulatedBy != null)
        {
            Assert.IsTrue(simulationOwnershipData.TryAcquire(entity.Id, simulatedBy, SimulationLockType.TRANSIENT));
        }
        return entity;
    }

    private Entity AddLocker(ServerPlayer simulatedBy)
    {
        ModuleEntity locker = ModuleEntity.MakeEmpty();
        locker.TechType = new NitroxTechType("Locker");
        return Add(locker, simulatedBy);
    }
}

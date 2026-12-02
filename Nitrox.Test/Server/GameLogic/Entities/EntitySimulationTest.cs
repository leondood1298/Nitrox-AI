using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.GameLogic;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Who gets an entity when its simulating player leaves or cannot simulate it. An entity nobody can simulate stays
///     frozen for everyone: a base power source neither generates nor loses what other players take from it.
///     <para>
///         An exclusive lock means a player is piloting or controlling the entity right now. The server's bookkeeping
///         (cells coming into view, reassignment, forced assignment, movement hand-off) must not weaken or remove it;
///         only the player's own explicit request or the control lifecycle may.
///     </para>
/// </summary>
[TestClass]
public sealed class EntitySimulationTest
{
    private static readonly NitroxId vehicleId = new("00000000-0000-0000-0000-000000000900");

    [TestMethod]
    public void PlayersInTheWorldComeBeforePlayersStillLoading()
    {
        ScannerRoomScenarioFixture scenario = new();
        Player loading = scenario.PlayerA;
        Player inTheWorld = scenario.PlayerB;
        inTheWorld.HasFinishedInitialSync = true;
        inTheWorld.HasReportedPosition = true;

        CollectionAssert.AreEqual(new[] { inTheWorld, loading }, EntitySimulation.PreferPlayersInTheWorld([loading, inTheWorld]));

        loading.HasFinishedInitialSync = true;
        loading.HasReportedPosition = true;
        CollectionAssert.AreEqual(new[] { loading, inTheWorld }, EntitySimulation.PreferPlayersInTheWorld([loading, inTheWorld]), "Order among equals is kept.");
    }

    [TestMethod]
    public void EntityIsNotGivenToALoadingPlayerWhileSomeoneIsInTheWorld()
    {
        ScannerRoomScenarioFixture scenario = new();
        ModuleEntity source = AddSolarPanel(scenario);
        scenario.PlayerA.HasFinishedInitialSync = false;
        scenario.PlayerB.HasFinishedInitialSync = true;
        scenario.PlayerB.HasReportedPosition = true;

        List<Player> candidates = EntitySimulation.PreferPlayersInTheWorld([scenario.PlayerA, scenario.PlayerB]);
        Assert.IsTrue(scenario.EntitySimulation.TryAssignEntityToPlayers(candidates, source, false, out List<SimulatedEntity> assigned));

        Assert.AreEqual(scenario.PlayerB.SessionId, assigned.Single().SessionId);
        Assert.AreEqual(scenario.PlayerB, scenario.Ownership.GetPlayerForLock(source.Id));
    }

    [TestMethod]
    public void LoadingPlayerStillGetsTheEntityWhenNobodyElseIsThere()
    {
        ScannerRoomScenarioFixture scenario = new();
        ModuleEntity source = AddSolarPanel(scenario);
        scenario.PlayerA.HasFinishedInitialSync = false;

        Assert.IsTrue(scenario.EntitySimulation.TryAssignEntityToPlayers(EntitySimulation.PreferPlayersInTheWorld([scenario.PlayerA]), source, false, out _));

        Assert.AreEqual(scenario.PlayerA, scenario.Ownership.GetPlayerForLock(source.Id));
    }

    [TestMethod]
    public void PlayerWhoCannotSimulateAnEntityHandsItToAnotherPlayer()
    {
        ScannerRoomScenarioFixture scenario = new();
        ModuleEntity source = AddSolarPanel(scenario);
        scenario.PlayerB.HasFinishedInitialSync = true;
        scenario.PlayerB.HasReportedPosition = true;
        Assert.IsTrue(scenario.Ownership.TryAcquire(source.Id, scenario.PlayerA, SimulationLockType.TRANSIENT));

        Assert.IsTrue(scenario.EntitySimulation.TryReleaseBackgroundSimulation(scenario.PlayerA, source, [scenario.PlayerB], out List<SimulatedEntity> takenOver));

        Assert.IsNotNull(takenOver);
        Assert.AreEqual(scenario.PlayerB.SessionId, takenOver.Single().SessionId);
        Assert.AreEqual(scenario.PlayerB, scenario.Ownership.GetPlayerForLock(source.Id));
    }

    [TestMethod]
    public void ReleasedEntityWithNobodyElseIsLeftWithoutASimulatingPlayer()
    {
        ScannerRoomScenarioFixture scenario = new();
        ModuleEntity source = AddSolarPanel(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(source.Id, scenario.PlayerA, SimulationLockType.TRANSIENT));

        Assert.IsTrue(scenario.EntitySimulation.TryReleaseBackgroundSimulation(scenario.PlayerA, source, [], out List<SimulatedEntity> takenOver));

        Assert.IsNull(takenOver);
        Assert.IsNull(scenario.Ownership.GetPlayerForLock(source.Id));
    }

    [TestMethod]
    public void OnlyTheSimulatingPlayerCanHandAnEntityBack()
    {
        ScannerRoomScenarioFixture scenario = new();
        ModuleEntity source = AddSolarPanel(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(source.Id, scenario.PlayerA, SimulationLockType.TRANSIENT));

        Assert.IsFalse(scenario.EntitySimulation.TryReleaseBackgroundSimulation(scenario.PlayerB, source, [scenario.PlayerA], out List<SimulatedEntity> takenOver));

        Assert.IsNull(takenOver);
        Assert.AreEqual(scenario.PlayerA, scenario.Ownership.GetPlayerForLock(source.Id));
    }

    [TestMethod]
    public void ExclusiveLockIsNotReleasedThisWay()
    {
        // Piloting or controlling something ends through its own lifecycle, not through a background release.
        ScannerRoomScenarioFixture scenario = new();
        ModuleEntity source = AddSolarPanel(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(source.Id, scenario.PlayerA, SimulationLockType.EXCLUSIVE));

        Assert.IsFalse(scenario.EntitySimulation.TryReleaseBackgroundSimulation(scenario.PlayerA, source, [scenario.PlayerB], out _));

        Assert.IsTrue(scenario.Ownership.TryGetLock(source.Id, out SimulationOwnershipData.PlayerLock heldLock));
        Assert.AreEqual(scenario.PlayerA, heldLock.Player);
        Assert.AreEqual(SimulationLockType.EXCLUSIVE, heldLock.LockType);
    }

    [TestMethod]
    public void RefreshKeepsThePlayersOwnExclusiveLock()
    {
        ScannerRoomScenarioFixture scenario = new();
        WorldEntity vehicle = AddVehicle(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicleId, scenario.PlayerA, SimulationLockType.EXCLUSIVE));

        SimulatedEntity refreshed = scenario.EntitySimulation.TryAcquireEntity(scenario.PlayerA, vehicle, propagate: true).Single();

        Assert.AreEqual(SimulationLockType.EXCLUSIVE, refreshed.LockType, "Players are told the lock that is actually held.");
        AssertLock(scenario, scenario.PlayerA, SimulationLockType.EXCLUSIVE);
    }

    [TestMethod]
    public void RefreshForAnotherPlayerDoesNotTakeAnExclusiveLock()
    {
        ScannerRoomScenarioFixture scenario = new();
        WorldEntity vehicle = AddVehicle(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicleId, scenario.PlayerA, SimulationLockType.EXCLUSIVE));

        Assert.AreEqual(0, scenario.EntitySimulation.TryAcquireEntity(scenario.PlayerB, vehicle, propagate: true).Count());

        AssertLock(scenario, scenario.PlayerA, SimulationLockType.EXCLUSIVE);
    }

    [TestMethod]
    public void ExplicitRequestByTheHolderIsAppliedExactly()
    {
        // Leaving a vehicle asks for a transient lock on it; that request has to take effect.
        ScannerRoomScenarioFixture scenario = new();
        WorldEntity vehicle = AddVehicle(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicleId, scenario.PlayerA, SimulationLockType.EXCLUSIVE));

        SimulatedEntity changed = scenario.EntitySimulation.TryAcquireEntity(scenario.PlayerA, vehicle, propagate: true,
            SimulationLockType.TRANSIENT, explicitRequest: true).Single();

        Assert.AreEqual(SimulationLockType.TRANSIENT, changed.LockType);
        AssertLock(scenario, scenario.PlayerA, SimulationLockType.TRANSIENT);
    }

    [TestMethod]
    public void ForcedAssignmentDoesNotTakeAnExclusiveLockFromAnotherPlayer()
    {
        ScannerRoomScenarioFixture scenario = new();
        WorldEntity vehicle = AddVehicle(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicleId, scenario.PlayerA, SimulationLockType.EXCLUSIVE));

        Assert.AreEqual(0, scenario.EntitySimulation.AssignEntityToPlayer(vehicle, scenario.PlayerB, propagate: true).Count());

        AssertLock(scenario, scenario.PlayerA, SimulationLockType.EXCLUSIVE);
    }

    [TestMethod]
    public void ForcedAssignmentTakesOverATransientLock()
    {
        // A player dropping an item becomes its simulating player even if someone else simulated it in the background.
        ScannerRoomScenarioFixture scenario = new();
        WorldEntity vehicle = AddVehicle(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicleId, scenario.PlayerA, SimulationLockType.TRANSIENT));

        SimulatedEntity assigned = scenario.EntitySimulation.AssignEntityToPlayer(vehicle, scenario.PlayerB, propagate: true).Single();

        Assert.AreEqual(scenario.PlayerB.SessionId, assigned.SessionId);
        AssertLock(scenario, scenario.PlayerB, SimulationLockType.TRANSIENT);
    }

    [TestMethod]
    public void ForcedAssignmentToTheHolderKeepsTheirExclusiveLock()
    {
        ScannerRoomScenarioFixture scenario = new();
        WorldEntity vehicle = AddVehicle(scenario);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicleId, scenario.PlayerA, SimulationLockType.EXCLUSIVE));

        SimulatedEntity assigned = scenario.EntitySimulation.AssignEntityToPlayer(vehicle, scenario.PlayerA, propagate: true).Single();

        Assert.AreEqual(SimulationLockType.EXCLUSIVE, assigned.LockType);
        AssertLock(scenario, scenario.PlayerA, SimulationLockType.EXCLUSIVE);
    }

    [TestMethod]
    public void VehicleHeldByAFarPlayerGoesToThePlayerWhoLoadedItsSurroundings()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player near = scenario.Player(2, "Near", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, far);

        List<SimulatedEntity> changes = scenario.HandOver(near, [far]);

        Assert.AreEqual(near, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.AreEqual(near.SessionId, changes.Single().SessionId);
        Assert.AreEqual(SimulationLockType.TRANSIENT, changes.Single().LockType);
    }

    [TestMethod]
    public void HolderWhoLeftTheSurroundingsHandsTheVehicleToThePlayerWhoHasThem()
    {
        HandOverScenario scenario = new();
        Player leaving = scenario.Player(1, "Leaving", 1000f);
        Player near = scenario.Player(2, "Near", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, leaving);

        scenario.HandOver(leaving, [near]);

        Assert.AreEqual(near, scenario.Ownership.GetPlayerForLock(vehicle.Id));
    }

    [TestMethod]
    public void NothingMovesWhenNobodyHasTheSurroundingsLoaded()
    {
        // The far holder's game holds the vehicle still, but nobody would do better: a base keeps running as before.
        HandOverScenario scenario = new();
        Player holder = scenario.Player(1, "Holder", 1000f);
        Player other = scenario.Player(2, "Other", -1000f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, holder);

        Assert.AreEqual(0, scenario.HandOver(holder, [other]).Count);
        Assert.AreEqual(0, scenario.HandOver(other, [holder]).Count);
        Assert.AreEqual(holder, scenario.Ownership.GetPlayerForLock(vehicle.Id));
    }

    [TestMethod]
    public void HolderWhoStillHasTheSurroundingsKeepsTheVehicleAndAReturningPlayerDoesNotTakeItBack()
    {
        HandOverScenario scenario = new();
        Player holder = scenario.Player(1, "Holder", 30f);
        Player nearer = scenario.Player(2, "Nearer", 1f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, holder);

        Assert.AreEqual(0, scenario.HandOver(nearer, [holder]).Count);
        Assert.AreEqual(holder, scenario.Ownership.GetPlayerForLock(vehicle.Id));
    }

    [TestMethod]
    public void ExclusiveLockIsNeverTakenByTheSurroundingsRule()
    {
        HandOverScenario scenario = new();
        Player pilot = scenario.Player(1, "Pilot", 1000f);
        Player near = scenario.Player(2, "Near", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicle.Id, pilot, SimulationLockType.EXCLUSIVE));

        Assert.AreEqual(0, scenario.HandOver(near, [pilot]).Count);
        Assert.IsTrue(scenario.Ownership.TryGetLock(vehicle.Id, out SimulationOwnershipData.PlayerLock heldLock));
        Assert.AreEqual(pilot, heldLock.Player);
        Assert.AreEqual(SimulationLockType.EXCLUSIVE, heldLock.LockType);
    }

    [TestMethod]
    public void PlayerStillLoadingIsNotGivenTheVehicle()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player loading = scenario.Player(2, "Loading", 10f, inTheWorld: false);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, far);

        Assert.AreEqual(0, scenario.HandOver(loading, [far]).Count);
        Assert.AreEqual(0, scenario.HandOver(far, [loading]).Count);

        loading.HasFinishedInitialSync = true;
        loading.HasReportedPosition = true;
        Assert.AreEqual(1, scenario.HandOver(loading, [far], EntitySimulation.HandOverTrigger.SYNC_FINISHED).Count);
        Assert.AreEqual(loading, scenario.Ownership.GetPlayerForLock(vehicle.Id));
    }

    [TestMethod]
    public void BaseMovesWithItsPowerSourcesScannerRoomAndDockedCamerasButNotWhatIsControlled()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player inside = scenario.Player(2, "Inside", 300f);
        Player controller = scenario.Player(3, "Controller", 2000f);
        BuildEntity builtBase = SimulationSurroundingsTest.CreateBase(new NitroxId(), HandOverScenario.Place);
        scenario.AddGlobal(builtBase);
        inside.SubRootId = Optional.Of(builtBase.Id);
        ModuleEntity solarPanel = ModuleEntity.MakeEmpty();
        solarPanel.Id = new NitroxId();
        scenario.AddGlobal(solarPanel, builtBase);
        MapRoomEntity room = new(new NitroxId(), builtBase.Id, new NitroxInt3());
        scenario.AddGlobal(room, builtBase);
        WorldEntity dockedCamera = scenario.AddChild(Camera(), room);
        WorldEntity controlledCamera = scenario.AddChild(Camera(), room);
        scenario.Hold(builtBase, far);
        scenario.Hold(solarPanel, far);
        scenario.Hold(room, far);
        Assert.IsTrue(scenario.Ownership.TryAcquire(controlledCamera.Id, controller, SimulationLockType.EXCLUSIVE));

        List<SimulatedEntity> changes = scenario.HandOver(inside, [far, controller], EntitySimulation.HandOverTrigger.ENTERED);

        CollectionAssert.AreEquivalent(new[] { builtBase.Id, solarPanel.Id, room.Id, dockedCamera.Id }, changes.Select(change => change.Id).ToArray(),
            "The camera nobody simulated is given with its room, as when a room is built.");
        Assert.IsTrue(changes.All(change => change.SessionId == inside.SessionId));
        Assert.AreEqual(controller, scenario.Ownership.GetPlayerForLock(controlledCamera.Id));
    }

    [TestMethod]
    public void DescendantHeldByAPlayerAtTheBaseStaysWithThem()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player near = scenario.Player(2, "Near", 10f);
        Player alsoNear = scenario.Player(3, "AlsoNear", 20f);
        BuildEntity builtBase = SimulationSurroundingsTest.CreateBase(new NitroxId(), HandOverScenario.Place);
        scenario.AddGlobal(builtBase);
        ModuleEntity solarPanel = ModuleEntity.MakeEmpty();
        solarPanel.Id = new NitroxId();
        scenario.AddGlobal(solarPanel, builtBase);
        scenario.Hold(builtBase, far);
        scenario.Hold(solarPanel, alsoNear);

        scenario.HandOver(near, [far, alsoNear]);

        Assert.AreEqual(near, scenario.Ownership.GetPlayerForLock(builtBase.Id));
        Assert.AreEqual(alsoNear, scenario.Ownership.GetPlayerForLock(solarPanel.Id));
    }

    [TestMethod]
    public async Task DisconnectGivesTheBaseToThePlayerThereNotToTheFirstConnected()
    {
        ConnectedPlayers players = new();
        ScannerRoomScenarioFixture scenario = new(connectedPlayers: players);
        Player leaving = scenario.PlayerA;
        Player farFirst = scenario.PlayerB;
        Player atTheBase = players.Connect("AtTheBase");
        foreach (Player player in new[] { leaving, farFirst, atTheBase })
        {
            player.HasFinishedInitialSync = true;
            player.HasReportedPosition = true;
        }
        NitroxVector3 basePosition = new(5000f, -10f, 5000f);
        farFirst.Position = basePosition + new NitroxVector3(1000f, 0f, 0f);
        atTheBase.Position = basePosition + new NitroxVector3(10f, 0f, 0f);
        BuildEntity builtBase = SimulationSurroundingsTest.CreateBase(new NitroxId(), basePosition);
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(builtBase);
        ModuleEntity solarPanel = ModuleEntity.MakeEmpty();
        solarPanel.Id = new NitroxId();
        solarPanel.ParentId = builtBase.Id;
        builtBase.ChildEntities.Add(solarPanel);
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(solarPanel);
        Assert.IsTrue(scenario.Ownership.TryAcquire(builtBase.Id, leaving, SimulationLockType.TRANSIENT));
        Assert.IsTrue(scenario.Ownership.TryAcquire(solarPanel.Id, leaving, SimulationLockType.TRANSIENT));

        await scenario.DisconnectAsync(leaving);

        Assert.AreEqual(atTheBase, scenario.Ownership.GetPlayerForLock(builtBase.Id));
        Assert.AreEqual(atTheBase, scenario.Ownership.GetPlayerForLock(solarPanel.Id));
    }

    [TestMethod]
    public async Task DisconnectStillGivesTheBaseToAFarPlayerWhenNobodyIsThere()
    {
        ConnectedPlayers players = new();
        ScannerRoomScenarioFixture scenario = new(connectedPlayers: players);
        Player leaving = scenario.PlayerA;
        Player farLoading = scenario.PlayerB;
        Player far = players.Connect("Far");
        far.HasFinishedInitialSync = true;
        far.HasReportedPosition = true;
        NitroxVector3 basePosition = new(5000f, -10f, 5000f);
        farLoading.Position = basePosition + new NitroxVector3(100f, 0f, 0f);
        far.Position = basePosition + new NitroxVector3(1000f, 0f, 0f);
        BuildEntity builtBase = SimulationSurroundingsTest.CreateBase(new NitroxId(), basePosition);
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(builtBase);
        Assert.IsTrue(scenario.Ownership.TryAcquire(builtBase.Id, leaving, SimulationLockType.TRANSIENT));

        await scenario.DisconnectAsync(leaving);

        Assert.AreEqual(far, scenario.Ownership.GetPlayerForLock(builtBase.Id), "Somebody has to hold it; a player in the world before one still loading.");
    }

    [TestMethod]
    public void MovementUnderTheThresholdOnEveryAxisIsNotAMove()
    {
        NitroxVector3 last = new(10f, 10f, 10f);
        float under = EntitySimulation.MOVED_THRESHOLD - 0.1f;

        Assert.IsFalse(EntitySimulation.HasMovedSinceCheck(last, last + new NitroxVector3(under, -under, under)));
        Assert.IsTrue(EntitySimulation.HasMovedSinceCheck(last, last + new NitroxVector3(0f, EntitySimulation.MOVED_THRESHOLD, 0f)));
        Assert.IsTrue(EntitySimulation.HasMovedSinceCheck(null, last), "A player never looked at is looked at.");
    }

    [TestMethod]
    public async Task PlayerWhoMovesUnderTheThresholdIsNotLookedAtAgain()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player near = scenario.Player(2, "Near", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, far);
        NitroxVector3 lastCheck = near.Position + new NitroxVector3(EntitySimulation.MOVED_THRESHOLD - 1f, 0f, 0f);
        near.LastSurroundingsCheckPosition = lastCheck;

        await scenario.Simulation.HandOverIfPlayerMovedAsync(near);

        Assert.AreEqual(far, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.AreEqual(lastCheck, near.LastSurroundingsCheckPosition);
    }

    [TestMethod]
    public async Task PlayerWhoSwimsUpToAHangingVehicleTakesItWithoutACellChange()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player swimmer = scenario.Player(2, "Swimmer", 100f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, far);
        await scenario.Simulation.HandOverIfPlayerMovedAsync(swimmer);
        Assert.AreEqual(far, scenario.Ownership.GetPlayerForLock(vehicle.Id));

        swimmer.Position = HandOverScenario.Place + new NitroxVector3(20f, 0f, 0f);
        await scenario.Simulation.HandOverIfPlayerMovedAsync(swimmer);

        Assert.AreEqual(swimmer, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.AreEqual(swimmer.Position, swimmer.LastSurroundingsCheckPosition);
    }

    [TestMethod]
    public async Task FirstPositionOfASessionIsLookedAtEvenWhereThePlayerWasLastSeen()
    {
        HandOverScenario scenario = new();
        Player far = scenario.Player(1, "Far", 1000f);
        Player returning = scenario.Player(2, "Returning", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, far);
        // Joined where the server last had them: the game has not said so yet, and nothing was taken at the join
        returning.HasReportedPosition = false;
        returning.LastSurroundingsCheckPosition = returning.Position;

        await scenario.Simulation.HandOverIfPlayerMovedAsync(returning);

        Assert.IsTrue(returning.HasReportedPosition);
        Assert.AreEqual(returning, scenario.Ownership.GetPlayerForLock(vehicle.Id));
    }

    [TestMethod]
    public void EveryTriggerRemembersWhereThePlayerWasLookedAt()
    {
        HandOverScenario scenario = new();
        Player player = scenario.Player(1, "Player", 10f);

        foreach (EntitySimulation.HandOverTrigger trigger in new[] { EntitySimulation.HandOverTrigger.CELLS, EntitySimulation.HandOverTrigger.SYNC_FINISHED, EntitySimulation.HandOverTrigger.ENTERED })
        {
            player.Position += new NitroxVector3(1f, 0f, 0f);
            scenario.HandOver(player, [], trigger);
            Assert.AreEqual(player.Position, player.LastSurroundingsCheckPosition, trigger.ToString());
        }
    }

    [TestMethod]
    public void VehicleThatLeftItsHolderGoesToThePlayerItCameTo()
    {
        HandOverScenario scenario = new();
        Player holder = scenario.Player(1, "Holder", 10f);
        Player downstream = scenario.Player(2, "Downstream", 200f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, holder);
        NitroxVector3 drifted = HandOverScenario.Place + new NitroxVector3(190f, 0f, 0f);
        vehicle.Transform.Position = drifted;

        List<SimulatedEntity> changes = [];
        scenario.Simulation.HandOverRootIfHolderLeft(vehicle, drifted, [holder, downstream], changes);

        Assert.AreEqual(downstream, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.AreEqual(downstream.SessionId, changes.Single().SessionId);
    }

    [TestMethod]
    public void HolderWhoseGameCannotSimulateTheVehicleHandsItToAPlayerWhoHasItLoaded()
    {
        // The server counts the holder as loaded (40 m), but the holder's game holds the vehicle still
        HandOverScenario scenario = new();
        Player holder = scenario.Player(1, "Holder", 40f);
        Player near = scenario.Player(2, "Near", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, holder);

        List<SimulatedEntity> changes = [];
        Assert.IsTrue(scenario.Simulation.TryRefuseBackgroundSimulation(holder, vehicle, [near], changes));

        Assert.AreEqual(near, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.AreEqual(near.SessionId, changes.Single().SessionId);
        Assert.IsTrue(EntitySimulation.HasRefused(holder, vehicle.Id));
    }

    [TestMethod]
    public void HolderWhoCannotSimulateTheVehicleKeepsItWhenNobodyElseHasItLoaded()
    {
        HandOverScenario scenario = new();
        Player holder = scenario.Player(1, "Holder", 40f);
        Player far = scenario.Player(2, "Far", 1000f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, holder);

        List<SimulatedEntity> changes = [];
        Assert.IsTrue(scenario.Simulation.TryRefuseBackgroundSimulation(holder, vehicle, [far], changes));

        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual(holder, scenario.Ownership.GetPlayerForLock(vehicle.Id), "Anybody else would hold it still too; every game shows it where the holder has it.");
        Assert.AreEqual(0, scenario.HandOver(holder, [far]).Count);
    }

    [TestMethod]
    public void VehicleDoesNotGoBackAndForthBetweenTwoPlayersWhoBothCannotSimulateIt()
    {
        HandOverScenario scenario = new();
        Player first = scenario.Player(1, "First", 40f);
        Player second = scenario.Player(2, "Second", 30f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, first);

        List<SimulatedEntity> changes = [];
        scenario.Simulation.TryRefuseBackgroundSimulation(first, vehicle, [second], changes);
        Assert.AreEqual(second, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        scenario.Simulation.TryRefuseBackgroundSimulation(second, vehicle, [first], changes);
        Assert.AreEqual(second, scenario.Ownership.GetPlayerForLock(vehicle.Id), "The first one said it cannot either.");

        // Neither player's packets move it while both refusals hold
        for (int round = 0; round < 5; round++)
        {
            scenario.HandOver(first, [second]);
            scenario.HandOver(second, [first]);
        }
        Assert.AreEqual(second, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.AreEqual(1, changes.Count);
    }

    [TestMethod]
    public void RefusalIsForgottenWhenThePlayerMovedAndThenTheVehicleCanComeBack()
    {
        HandOverScenario scenario = new();
        Player refusing = scenario.Player(1, "Refusing", 40f);
        Player other = scenario.Player(2, "Other", 1000f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        scenario.Hold(vehicle, other);
        refusing.SimulationRefusals.Refuse(vehicle.Id, refusing.Position, HandOverScenario.Place);

        Assert.AreEqual(0, scenario.HandOver(refusing, [other]).Count);

        refusing.Position += new NitroxVector3(-EntitySimulation.MOVED_THRESHOLD - 10f, 0f, 0f);
        Assert.AreEqual(1, scenario.HandOver(refusing, [other], EntitySimulation.HandOverTrigger.MOVED).Count);
        Assert.IsFalse(EntitySimulation.HasRefused(refusing, vehicle.Id));
    }

    [TestMethod]
    public void OnlyTheBackgroundHolderCanRefuseAVehicle()
    {
        HandOverScenario scenario = new();
        Player pilot = scenario.Player(1, "Pilot", 1f);
        Player other = scenario.Player(2, "Other", 10f);
        GlobalRootEntity vehicle = scenario.AddVehicle();
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicle.Id, pilot, SimulationLockType.EXCLUSIVE));

        Assert.IsFalse(scenario.Simulation.TryRefuseBackgroundSimulation(pilot, vehicle, [other], []));
        Assert.IsFalse(scenario.Simulation.TryRefuseBackgroundSimulation(other, vehicle, [pilot], []));
        Assert.AreEqual(pilot, scenario.Ownership.GetPlayerForLock(vehicle.Id));
        Assert.IsFalse(EntitySimulation.HasRefused(other, vehicle.Id));
    }

    [TestMethod]
    public async Task RefusalsEndWithTheSession()
    {
        ConnectedPlayers players = new();
        ScannerRoomScenarioFixture scenario = new(connectedPlayers: players);
        Player leaving = scenario.PlayerA;
        GlobalRootEntity vehicle = new VehicleEntity(new NitroxId(), 0f, new NitroxTransform(new NitroxVector3(5000f, 0f, 0f), NitroxQuaternion.Identity, NitroxVector3.One),
            "exosuit-class-id", false, new NitroxId(), new NitroxTechType("Exosuit"), null);
        scenario.WorldEntityManager.AddOrUpdateGlobalRootEntity(vehicle);
        Assert.IsTrue(scenario.Ownership.TryAcquire(vehicle.Id, leaving, SimulationLockType.TRANSIENT));
        leaving.SimulationRefusals.Refuse(vehicle.Id, leaving.Position, vehicle.Transform.Position);

        await scenario.DisconnectAsync(leaving);

        Assert.IsFalse(EntitySimulation.HasRefused(leaving, vehicle.Id));
    }

    [TestMethod]
    public void PartsOfAPilotedCyclopsHeldByAFarPlayerGoToThePilot()
    {
        HandOverScenario scenario = new();
        Player pilot = scenario.Player(1, "Pilot", 300f);
        Player far = scenario.Player(2, "Far", 517f);
        GlobalRootEntity cyclops = scenario.AddVehicle();
        pilot.SubRootId = Optional.Of(cyclops.Id);
        ModuleEntity locker = ModuleEntity.MakeEmpty();
        locker.Id = new NitroxId();
        scenario.AddGlobal(locker, cyclops);
        PlayerEntity passenger = new(new NitroxTransform(HandOverScenario.Place, NitroxQuaternion.Identity, NitroxVector3.One), 0, "player", false, new NitroxId(),
            new NitroxTechType("Player"), null, null, []);
        scenario.AddGlobal(passenger, cyclops);
        Assert.IsTrue(scenario.Ownership.TryAcquire(cyclops.Id, pilot, SimulationLockType.EXCLUSIVE));
        scenario.Hold(locker, far);
        scenario.Hold(passenger, far);

        Assert.AreEqual(0, scenario.HandOver(far, [pilot]).Count, "Not looked at on every cell change.");
        List<SimulatedEntity> changes = scenario.HandOver(far, [pilot], EntitySimulation.HandOverTrigger.MOVED);

        Assert.AreEqual(locker.Id, changes.Single().Id);
        Assert.AreEqual(pilot, scenario.Ownership.GetPlayerForLock(locker.Id));
        Assert.IsTrue(scenario.Ownership.TryGetLock(cyclops.Id, out SimulationOwnershipData.PlayerLock pilotLock));
        Assert.AreEqual(SimulationLockType.EXCLUSIVE, pilotLock.LockType);
        Assert.AreEqual(far, scenario.Ownership.GetPlayerForLock(passenger.Id), "Nobody simulates another player.");
    }

    private static WorldEntity Camera() =>
        new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("MapRoomCamera"), 0, "camera-class-id", false, new NitroxId(), null);

    /// <summary>
    ///     A world of global entities and players at known places, without a network.
    /// </summary>
    private sealed class HandOverScenario
    {
        internal static readonly NitroxVector3 Place = new(-200f, -3f, 150f);

        private readonly EntityRegistry registry = new(NullLogger<EntityRegistry>.Instance);
        private readonly WorldEntityManager world;
        internal EntitySimulation Simulation { get; }

        internal SimulationOwnershipData Ownership { get; } = new();

        internal HandOverScenario()
        {
            IPacketSender packetSender = Substitute.For<IPacketSender>();
            PlayerManager playerManager = new(null!, null!, null!, NullLogger<PlayerManager>.Instance);
            world = new WorldEntityManager(packetSender, registry, null!, playerManager, null!, NullLogger<WorldEntityManager>.Instance);
            ScannerRoomManager manager = ScannerRoomScenarioFixture.CreateManager(registry, Ownership, new ScannerRoomDiagnostics(NullLogger<ScannerRoomDiagnostics>.Instance),
                packetSender, playerManager, world);
            Simulation = new EntitySimulation(packetSender, registry, world, Ownership, playerManager, manager, NullLogger<EntitySimulation>.Instance);
        }

        /// <param name="distance">How far from <see cref="Place" />, along x.</param>
        internal Player Player(ushort sessionId, string name, float distance, bool inTheWorld = true) =>
            SimulationSurroundingsTest.CreatePlayer(sessionId, name, Place + new NitroxVector3(distance, 0f, 0f), inTheWorld);

        internal GlobalRootEntity AddVehicle()
        {
            VehicleEntity vehicle = new(new NitroxId(), 0f, new NitroxTransform(Place, NitroxQuaternion.Identity, NitroxVector3.One), "exosuit-class-id", false, new NitroxId(),
                new NitroxTechType("Exosuit"), null);
            AddGlobal(vehicle);
            return vehicle;
        }

        internal void AddGlobal(GlobalRootEntity entity, Entity? parent = null)
        {
            if (parent != null)
            {
                entity.ParentId = parent.Id;
                parent.ChildEntities.Add(entity);
            }
            registry.AddEntity(entity);
            world.AddOrUpdateGlobalRootEntity(entity, false);
        }

        internal WorldEntity AddChild(WorldEntity entity, Entity parent)
        {
            entity.ParentId = parent.Id;
            parent.ChildEntities.Add(entity);
            registry.AddEntity(entity);
            return entity;
        }

        internal void Hold(Entity entity, Player player) => Assert.IsTrue(Ownership.TryAcquire(entity.Id, player, SimulationLockType.TRANSIENT));

        internal List<SimulatedEntity> HandOver(Player changedPlayer, List<Player> otherPlayers, EntitySimulation.HandOverTrigger trigger = EntitySimulation.HandOverTrigger.CELLS)
        {
            List<SimulatedEntity> changes = [];
            Simulation.HandOverBySurroundings(changedPlayer, trigger, changes, otherPlayers);
            return changes;
        }
    }

    private static ModuleEntity AddSolarPanel(ScannerRoomScenarioFixture scenario)
    {
        ModuleEntity source = ModuleEntity.MakeEmpty();
        source.Id = new NitroxId();
        scenario.EntityRegistry.AddEntity(source);
        return source;
    }

    private static WorldEntity AddVehicle(ScannerRoomScenarioFixture scenario)
    {
        WorldEntity vehicle = new(new NitroxVector3(10f, -20f, 0f), NitroxQuaternion.Identity, NitroxVector3.One,
            new NitroxTechType("Seamoth"), 0, "seamoth-class-id", false, vehicleId, null);
        scenario.EntityRegistry.AddEntity(vehicle);
        return vehicle;
    }

    private static void AssertLock(ScannerRoomScenarioFixture scenario, Player expectedPlayer, SimulationLockType expectedType)
    {
        Assert.IsTrue(scenario.Ownership.TryGetLock(vehicleId, out SimulationOwnershipData.PlayerLock heldLock));
        Assert.AreEqual(expectedPlayer.SessionId, heldLock.Player.SessionId);
        Assert.AreEqual(expectedType, heldLock.LockType);
    }
}

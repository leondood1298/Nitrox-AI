using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public class EntitySimulationAuditTest
{
    private static readonly DateTimeOffset start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private ItemClaimScenario scenario = null!;
    private WorldEntity fish = null!;

    [TestInitialize]
    public void Setup()
    {
        scenario = new ItemClaimScenario();
        fish = new WorldEntity(new NitroxVector3(-200, -30, 700), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Hoopfish"), 0, "hoopfish", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(fish);
        scenario.Ownership.TryAcquire(fish.Id, scenario.PlayerA, SimulationLockType.TRANSIENT);
    }

    [TestMethod]
    public void AuditLocks_HolderWithoutTheCell_GoesAfterTheGraceToAPlayerWhoHasIt()
    {
        scenario.PlayerB.AddCells([fish.AbsoluteEntityCell]);

        Audit(start).Should().BeEmpty();
        List<SimulatedEntity> changes = Audit(start + EntitySimulation.AUDIT_GRACE);

        scenario.Ownership.GetPlayerForLock(fish.Id).Should().Be(scenario.PlayerB);
        changes.Should().ContainSingle().Which.SessionId.Should().Be(scenario.PlayerB.SessionId);
    }

    [TestMethod]
    public void AuditLocks_NobodyHasTheCell_DroppedAfterTheGrace()
    {
        Audit(start);
        List<SimulatedEntity> changes = Audit(start + EntitySimulation.AUDIT_GRACE);

        scenario.Ownership.GetPlayerForLock(fish.Id).Should().BeNull();
        changes.Should().ContainSingle().Which.SessionId.Should().Be(SessionId.SERVER_ID);
    }

    [TestMethod]
    public void AuditLocks_CellBackWithinTheGrace_Kept()
    {
        Audit(start);
        scenario.PlayerA.AddCells([fish.AbsoluteEntityCell]);
        Audit(start + EntitySimulation.AUDIT_GRACE);
        scenario.PlayerA.RemoveCells([fish.AbsoluteEntityCell]);

        // Lost again: the grace starts over
        Audit(start + EntitySimulation.AUDIT_GRACE * 2).Should().BeEmpty();
        scenario.Ownership.GetPlayerForLock(fish.Id).Should().Be(scenario.PlayerA);
    }

    [TestMethod]
    public void AuditLocks_ExclusiveLockOrVehicle_NeverTaken()
    {
        scenario.Ownership.TryAcquire(fish.Id, scenario.PlayerA, SimulationLockType.EXCLUSIVE);
        VehicleEntity seamoth = new(new NitroxId(), 0f, new NitroxTransform(new NitroxVector3(-200, -10, 100), NitroxQuaternion.Identity, NitroxVector3.One), "seamoth",
                                    false, new NitroxId(), new NitroxTechType("Seamoth"), null);
        scenario.EntityRegistry.AddOrUpdate(seamoth);
        scenario.Ownership.TryAcquire(seamoth.Id, scenario.PlayerA, SimulationLockType.TRANSIENT);

        Audit(start);
        Audit(start + EntitySimulation.AUDIT_GRACE).Should().BeEmpty();

        scenario.Ownership.GetPlayerForLock(fish.Id).Should().Be(scenario.PlayerA);
        scenario.Ownership.GetPlayerForLock(seamoth.Id).Should().Be(scenario.PlayerA);
    }

    private List<SimulatedEntity> Audit(DateTimeOffset now)
    {
        List<SimulatedEntity> changes = [];
        scenario.EntitySimulation.AuditLocks(now, changes);
        return changes;
    }
}

using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public class CyclopsDamagePointRepairsTest
{
    [TestMethod]
    public void AddRepair_TwoPlayersWeldOneBreach_WeldsAddUp()
    {
        CyclopsDamagePointMetadata breach = new(1f);

        breach = CyclopsDamagePointRepairs.AddRepair(breach, 10f, 50f)!;
        breach = CyclopsDamagePointRepairs.AddRepair(breach, 15f, 50f)!;

        breach.Health.Should().Be(26f);
    }

    [TestMethod]
    public void AddRepair_WeldBeyondFullHealth_StopsAtFullHealth()
    {
        CyclopsDamagePointRepairs.AddRepair(new CyclopsDamagePointMetadata(45f), 10f, 50f)!.Health.Should().Be(50f);
    }

    [TestMethod]
    [DataRow(50f, 10f)]
    [DataRow(20f, 0f)]
    public void AddRepair_WholeBreachOrNoWeld_ChangesNothing(float health, float amount)
    {
        CyclopsDamagePointRepairs.AddRepair(new CyclopsDamagePointMetadata(health), amount, 50f).Should().BeNull();
    }
}

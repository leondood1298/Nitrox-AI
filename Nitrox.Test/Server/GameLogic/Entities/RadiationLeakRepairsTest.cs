using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class RadiationLeakRepairsTest
{
    [TestMethod]
    public void TwoPlayersWeldingOneLeak_AddUp()
    {
        RadiationMetadata leak = new(30f);

        leak = RadiationLeakRepairs.AddRepair(leak, 10f, 100f, 500)!;
        leak = RadiationLeakRepairs.AddRepair(leak, 10f, 100f, 501)!;

        leak.Health.Should().Be(50f);
        leak.FixRealTime.Should().Be(-1f, "the leak is not sealed yet");
    }

    [TestMethod]
    public void TheWeldThatFillsTheLeak_SealsItAtTheServersTime()
    {
        RadiationMetadata leak = RadiationLeakRepairs.AddRepair(new RadiationMetadata(95f), 10f, 100f, 1234.5)!;

        leak.Health.Should().Be(100f);
        leak.FixRealTime.Should().Be(1234.5f);
    }

    [TestMethod]
    public void AWeldOnASealedLeak_ChangesNothing()
    {
        RadiationLeakRepairs.AddRepair(new RadiationMetadata(100f, 1000f), 10f, 100f, 2000).Should().BeNull("the leak keeps the time it was sealed at");
        RadiationLeakRepairs.AddRepair(new RadiationMetadata(40f), 0f, 100f, 2000).Should().BeNull();
    }
}

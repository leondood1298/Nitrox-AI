using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class OxygenTanksTest
{
    [TestMethod]
    public void OxygenIsReportedOncePerWholeUnit()
    {
        OxygenTanks.ShouldReport(20.3f, 20.1f, 45f).Should().BeFalse();
        OxygenTanks.ShouldReport(20.3f, 19.9f, 45f).Should().BeTrue();
    }

    [TestMethod]
    public void AFullTankIsReportedFull()
    {
        OxygenTanks.ShouldReport(44.6f, 45f, 45f).Should().BeTrue();
    }

    [TestMethod]
    public void AnEmptyTankIsReportedEmpty()
    {
        OxygenTanks.ShouldReport(0.4f, 0f, 45f).Should().BeTrue();
    }

    [TestMethod]
    public void UnchangedOxygenIsNotReported()
    {
        OxygenTanks.ShouldReport(45f, 45f, 45f).Should().BeFalse();
        OxygenTanks.ShouldReport(0f, 0f, 45f).Should().BeFalse();
    }
}

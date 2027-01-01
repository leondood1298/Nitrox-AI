using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class OxygenTanksTest
{
    [TestMethod]
    [DataRow(20.3f, 20.1f, false)]
    [DataRow(20.3f, 19.9f, true)]
    [DataRow(44.6f, 45f, true)]
    [DataRow(0.4f, 0f, true)]
    [DataRow(45f, 45f, false)]
    [DataRow(0f, 0f, false)]
    public void OxygenIsReportedOncePerWholeUnitAndWhenATankGetsFullOrEmpty(float previous, float current, bool reported)
    {
        OxygenTanks.ShouldReport(previous, current, 45f).Should().Be(reported);
    }
}

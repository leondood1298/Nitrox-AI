using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class FireExtinguishersTest
{
    [TestMethod]
    [DataRow(84.9f, 81.2f, false)]
    [DataRow(80.3f, 79.8f, true)]
    [DataRow(0.4f, 0f, true)]
    [DataRow(99f, 100f, true)]
    [DataRow(100f, 100f, false)]
    [DataRow(0f, 0f, false)]
    public void TheFuelIsReportedOncePerFiveUnitsAndWhenFullOrEmpty(float previous, float current, bool reported)
    {
        FireExtinguishers.ShouldReportFuel(previous, current, 100f).Should().Be(reported);
    }
}

using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class BaseFloodBroadcasterTest
{
    [TestMethod]
    [DataRow(null, 0f, false)]
    [DataRow(null, 1.5f, true)]
    [DataRow(1.5f, 1.51f, false)]
    [DataRow(1.5f, 1.6f, true)]
    // After the leaks are welded the water drains. A joiner must then find the base dry, not at the last high level.
    [DataRow(0.02f, 0f, true)]
    [DataRow(3f, 1f, true)]
    public void TheWaterIsReportedWhenItsAmountChangedEnoughOrItIsGone(float? lastSent, float current, bool expected)
    {
        Assert.AreEqual(expected, BaseFloodBroadcaster.ShouldSend(lastSent, current));
    }
}

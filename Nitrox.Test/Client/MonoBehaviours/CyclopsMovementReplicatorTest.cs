using NitroxClient.MonoBehaviours.Vehicles;

namespace Nitrox.Test.Client.MonoBehaviours;

/// <summary>
///     Whether a remote player's Cyclops counts as throttled, which sets its local noise and engine heat.
/// </summary>
[TestClass]
public sealed class CyclopsMovementReplicatorTest
{
    [TestMethod]
    public void CopyIsThrottledWhileThePilotThrottles()
    {
        CyclopsMovementReplicator.IsThrottledByPilot(true, true).Should().BeTrue();
    }

    [TestMethod]
    public void CopyIsNotThrottledWhileThePilotLetsGo()
    {
        CyclopsMovementReplicator.IsThrottledByPilot(false, true).Should().BeFalse();
    }

    [TestMethod]
    public void CopyIsNotThrottledOnceThePilotLeftTheHelm()
    {
        CyclopsMovementReplicator.IsThrottledByPilot(true, false).Should().BeFalse();
    }
}

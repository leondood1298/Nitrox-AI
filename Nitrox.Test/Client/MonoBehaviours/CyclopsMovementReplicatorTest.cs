using NitroxClient.MonoBehaviours.Vehicles;

namespace Nitrox.Test.Client.MonoBehaviours;

/// <summary>
///     Whether a copy of a Cyclops another player drives counts as throttled, which sets its noise and engine heat in the
///     game holding the copy.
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

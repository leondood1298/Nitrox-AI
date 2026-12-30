using NitroxClient.MonoBehaviours;

namespace Nitrox.Test.Client.MonoBehaviours;

[TestClass]
public sealed class PlayerMovementBroadcasterTest
{
    [TestMethod]
    [DataRow(true, true, true)]
    [DataRow(false, true, false)]
    [DataRow(true, false, false)]
    [DataRow(false, false, false)]
    public void MovementIsSentOnlyWhileJoinedWithASession(bool initialSyncCompleted, bool hasSessionId, bool expected)
    {
        // A kicked player in a Cyclops has no session id to send movement with
        PlayerMovementBroadcaster.IsInSession(initialSyncCompleted, hasSessionId).Should().Be(expected);
    }
}

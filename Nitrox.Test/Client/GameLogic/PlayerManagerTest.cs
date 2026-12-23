using Nitrox.Model.Core;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     A player who leaves before their announced join is acted on must not be created afterwards.
/// </summary>
[TestClass]
public sealed class PlayerManagerTest
{
    [TestMethod]
    public void APlayerWhoLeavesDuringTheirJoinIsLeftToTheJoinToRemove()
    {
        PlayerManager playerManager = new(null!, null!, null!);
        SessionId bob = 4;
        PlayerManager.PendingJoin join = new();
        playerManager.PendingJoins[bob] = join;

        playerManager.SchedulePlayerRemoval(bob);

        join.RemovalScheduled.Should().BeTrue();
    }
}

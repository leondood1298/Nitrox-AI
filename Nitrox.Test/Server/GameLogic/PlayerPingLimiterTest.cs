using Nitrox.Model.Core;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

[TestClass]
public sealed class PlayerPingLimiterTest
{
    [TestMethod]
    public void ABurstIsRelayedAndTheNextPingIsRefused()
    {
        PlayerPingLimiter limiter = new(new FakeTimeProvider());

        for (int i = 0; i < PlayerPingLimiter.BURST; i++)
        {
            Assert.IsTrue(limiter.TryPing((SessionId)1));
        }
        Assert.IsFalse(limiter.TryPing((SessionId)1));
    }

    [TestMethod]
    public void AnotherPlayerIsNotLimitedByTheFirst()
    {
        PlayerPingLimiter limiter = new(new FakeTimeProvider());
        for (int i = 0; i < PlayerPingLimiter.BURST; i++)
        {
            limiter.TryPing((SessionId)1);
        }

        Assert.IsTrue(limiter.TryPing((SessionId)2));
    }

    [TestMethod]
    public void PingsAreAllowedAgainOnceTheWindowHasPassed()
    {
        FakeTimeProvider time = new();
        PlayerPingLimiter limiter = new(time);
        for (int i = 0; i < PlayerPingLimiter.BURST; i++)
        {
            limiter.TryPing((SessionId)1);
        }

        time.Advance(PlayerPingLimiter.WINDOW);

        Assert.IsTrue(limiter.TryPing((SessionId)1));
    }
}

using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class CrashExplosionTest
{
    [TestMethod]
    public void TheSimulatingGamesExplosionIsSentToWhoeverSimulatesWhatItHits()
    {
        // Only that game runs Crash.Detonate: a vehicle, creature or other player's body it reaches would otherwise take nothing
        CrashExplosion.IsAttackOfThisGame(detonatesHere: true, hasId: true).Should().BeTrue();
        CrashExplosion.IsAttackOfThisGame(detonatesHere: false, hasId: true).Should().BeFalse("a copy only shows the explosion");
        CrashExplosion.IsAttackOfThisGame(detonatesHere: true, hasId: false).Should().BeFalse("a fish without an id explodes in every game");
    }
}

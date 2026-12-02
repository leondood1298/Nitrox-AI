using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class CrashExplosionTest
{
    [TestMethod]
    public void APlayerAtTheCentreTakesTheFullDamage()
    {
        CrashExplosion.DamageAt(50f, 10f, 0f).Should().BeApproximately(50f, 0.001f);
    }

    [TestMethod]
    public void TheDamageFallsOffWithDistanceAsTheGameDoes()
    {
        CrashExplosion.DamageAt(50f, 10f, 4f).Should().BeApproximately(30f, 0.001f);
    }

    [TestMethod]
    public void APlayerOutsideTheRadiusIsNotHurt()
    {
        CrashExplosion.DamageAt(50f, 10f, 12f).Should().Be(0f);
        CrashExplosion.DamageAt(50f, 0f, 0f).Should().Be(0f);
    }

    [TestMethod]
    public void TheSimulatingGamesExplosionIsSentToWhoeverSimulatesWhatItHits()
    {
        // Only that game runs Crash.Detonate: a vehicle or creature another game simulates would otherwise take nothing
        CrashExplosion.IsAttackOfThisGame(detonatesHere: true, hasId: true).Should().BeTrue();
        CrashExplosion.IsAttackOfThisGame(detonatesHere: false, hasId: true).Should().BeFalse("a copy shows the explosion and hurts only its own player");
        CrashExplosion.IsAttackOfThisGame(detonatesHere: true, hasId: false).Should().BeFalse("a fish without an id explodes in every game");
    }
}

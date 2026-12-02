namespace NitroxClient.GameLogic;

/// <summary>
///     A torpedo copy is shot with the launcher's part of the speed only, because SeamothTorpedo.Shoot adds the torpedo's
///     own speed to whatever it is given.
/// </summary>
[TestClass]
public sealed class BulletManagerTest
{
    private const float TORPEDO_OWN_SPEED = 10f;

    [TestMethod]
    public void ATorpedoFiredFromAStillLauncherSendsNoExtraSpeed()
    {
        BulletManager.GetTorpedoLauncherSpeed(10f, TORPEDO_OWN_SPEED).Should().Be(0f);
    }

    [TestMethod]
    public void ATorpedoFiredFromAMovingLauncherSendsTheLaunchersForwardSpeed()
    {
        BulletManager.GetTorpedoLauncherSpeed(17.5f, TORPEDO_OWN_SPEED).Should().Be(7.5f);
    }

    [TestMethod]
    public void TheCopyEndsWithTheShootersFlyingSpeed()
    {
        float shooterFlyingSpeed = TORPEDO_OWN_SPEED + 4f;
        float sent = BulletManager.GetTorpedoLauncherSpeed(shooterFlyingSpeed, TORPEDO_OWN_SPEED);

        // What SeamothTorpedo.Shoot does with the argument in the copy's game
        (TORPEDO_OWN_SPEED + sent).Should().Be(shooterFlyingSpeed);
    }
}

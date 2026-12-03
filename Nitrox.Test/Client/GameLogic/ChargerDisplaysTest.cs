using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class ChargerDisplaysTest
{
    private const float CHARGE_SPEED = 0.0015f;
    private const float DELTA_TIME = 0.02f;

    [TestMethod]
    public void ADeadBaseShowsTheUnpoweredScreenWhileACellNeedsCharge()
    {
        ChargerDisplays.ShowsPoweredScreen([(104f, 200f)], CHARGE_SPEED, DELTA_TIME, 0f).Should().BeFalse();
    }

    [TestMethod]
    public void ABaseWithPowerShowsThePoweredScreen()
    {
        ChargerDisplays.ShowsPoweredScreen([(104f, 200f)], CHARGE_SPEED, DELTA_TIME, 300f).Should().BeTrue();
    }

    [TestMethod]
    public void ABaseWithLessPowerThanOneFrameOfChargingShowsTheUnpoweredScreen()
    {
        // One frame for a 200 cell asks 0.006
        ChargerDisplays.ShowsPoweredScreen([(104f, 200f)], CHARGE_SPEED, DELTA_TIME, 0.005f).Should().BeFalse();
    }

    [TestMethod]
    public void AChargerWithNothingToChargeShowsThePoweredScreenOnADeadBase()
    {
        ChargerDisplays.ShowsPoweredScreen([(200f, 200f)], CHARGE_SPEED, DELTA_TIME, 0f).Should().BeTrue();
        ChargerDisplays.ShowsPoweredScreen([], CHARGE_SPEED, DELTA_TIME, 0f).Should().BeTrue();
    }

    [TestMethod]
    public void AChargerWithoutARelayShowsThePoweredScreen()
    {
        ChargerDisplays.ShowsPoweredScreen([(10f, 100f)], CHARGE_SPEED, DELTA_TIME, null).Should().BeTrue();
    }

    [TestMethod]
    public void ANearlyFullBatteryAsksOnlyForWhatIsMissing()
    {
        // 0.001 missing; the full frame step would be 0.003
        ChargerDisplays.ShowsPoweredScreen([(99.999f, 100f)], CHARGE_SPEED, DELTA_TIME, 0.002f).Should().BeTrue();
    }

    [TestMethod]
    public void AChargerHumsOnlyWhilePoweredAndSomethingNeedsCharge()
    {
        ChargerDisplays.Hums(true, [(50f, 100f)]).Should().BeTrue();
        ChargerDisplays.Hums(false, [(50f, 100f)]).Should().BeFalse();
        ChargerDisplays.Hums(true, [(100f, 100f)]).Should().BeFalse();
        ChargerDisplays.Hums(true, []).Should().BeFalse();
    }
}

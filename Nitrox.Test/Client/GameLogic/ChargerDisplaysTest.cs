using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class ChargerDisplaysTest
{
    private const float CHARGE_SPEED = 0.0015f;
    private const float DELTA_TIME = 0.02f;

    public static IEnumerable<object?[]> Chargers =>
    [
        [new[] { (104f, 200f) }, 0f, false],
        [new[] { (104f, 200f) }, 300f, true],
        // One frame for a 200 cell asks 0.006
        [new[] { (104f, 200f) }, 0.005f, false],
        [new[] { (200f, 200f) }, 0f, true],
        [Array.Empty<(float, float)>(), 0f, true],
        // Without a relay
        [new[] { (10f, 100f) }, null, true],
        // 0.001 missing; the full frame step would be 0.003
        [new[] { (99.999f, 100f) }, 0.002f, true]
    ];

    [TestMethod]
    [DynamicData(nameof(Chargers))]
    public void TheUnpoweredScreenShowsOnlyWhileACellNeedsMoreThanTheBaseHas((float Charge, float Capacity)[] batteries, float? relayPower, bool powered)
    {
        ChargerDisplays.ShowsPoweredScreen(batteries, CHARGE_SPEED, DELTA_TIME, relayPower).Should().Be(powered);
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

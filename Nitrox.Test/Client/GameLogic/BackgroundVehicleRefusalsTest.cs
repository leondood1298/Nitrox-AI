using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     When a game tells the server that it holds a vehicle still because the world around it is not built.
/// </summary>
[TestClass]
public sealed class BackgroundVehicleRefusalsTest
{
    private const float TICK = 1f / 30f;

    [TestMethod]
    public void ServerIsToldOnceTheWorldHasStayedUnsettledLongEnough()
    {
        BackgroundVehicleRefusals.State state = new();

        float time = 100f;
        for (; time < 100f + BackgroundVehicleRefusals.UNSETTLED_SECONDS - TICK; time += TICK)
        {
            Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time), "A moment of unbuilt world settles by itself.");
        }

        Assert.IsTrue(BackgroundVehicleRefusals.ShouldTell(state, true, false, 100f + BackgroundVehicleRefusals.UNSETTLED_SECONDS + 0.01f));
    }

    [TestMethod]
    public void ServerIsToldAgainOnlyAfterTheResendTime()
    {
        BackgroundVehicleRefusals.State state = new();
        float time = 0f;
        Assert.IsTrue(Tick(state, ref time, BackgroundVehicleRefusals.UNSETTLED_SECONDS + 0.1f));

        int told = 0;
        for (float end = time + BackgroundVehicleRefusals.RESEND_SECONDS - 0.1f; time < end;)
        {
            told += Tick(state, ref time, TICK) ? 1 : 0;
        }
        Assert.AreEqual(0, told);
        while (!Tick(state, ref time, TICK))
        {
            Assert.IsTrue(time < 20f, "Told again while it lasts.");
        }
    }

    [TestMethod]
    public void SettledWorldPilotingDockingOrAnotherHolderStartOver()
    {
        BackgroundVehicleRefusals.State state = new();
        float time = 0f;
        Tick(state, ref time, 1f);
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, true, time += TICK));
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time += TICK));
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time += 1f), "The unsettled time starts again after the world settled.");
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, false, false, time += TICK), "Piloted, docked, under construction or not held: never told.");
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time += TICK));
    }

    [TestMethod]
    public void VehicleNotLookedAtForAWhileStartsOver()
    {
        BackgroundVehicleRefusals.State state = new();
        float time = 0f;
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time));

        // Not held here for ten seconds, then held again with the world unsettled
        time += 10f;
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time));
        Assert.IsFalse(BackgroundVehicleRefusals.ShouldTell(state, true, false, time += TICK));
    }

    /// <summary>Checks every tick for <paramref name="duration" /> with the world unsettled; true if any check told.</summary>
    private static bool Tick(BackgroundVehicleRefusals.State state, ref float time, float duration)
    {
        bool told = false;
        for (float end = time + duration; time < end;)
        {
            time += TICK;
            told |= BackgroundVehicleRefusals.ShouldTell(state, true, false, time);
        }
        return told;
    }
}

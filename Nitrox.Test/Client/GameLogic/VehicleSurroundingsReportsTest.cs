using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     When a game tells the server whether the world around a vehicle is built there.
/// </summary>
[TestClass]
public sealed class VehicleSurroundingsReportsTest
{
    private const float STEP = 0.02f;

    [TestMethod]
    public void SettledIsToldAtOnceAndOnlyOnce()
    {
        VehicleSurroundingsReports.State state = new();

        Assert.AreEqual(true, VehicleSurroundingsReports.Decide(state, true, 10f));
        Assert.IsNull(VehicleSurroundingsReports.Decide(state, true, 10f + STEP));
        Assert.IsNull(VehicleSurroundingsReports.Decide(state, true, 300f - STEP * 100f), "No repeats.");
    }

    [TestMethod]
    public void UnsettledIsToldOnlyOnceItHasLasted()
    {
        VehicleSurroundingsReports.State state = new();
        Assert.AreEqual(true, VehicleSurroundingsReports.Decide(state, true, 0f));

        bool? told = null;
        float time = STEP;
        for (; time < VehicleSurroundingsReports.UNSETTLED_SECONDS - STEP; time += STEP)
        {
            told ??= VehicleSurroundingsReports.Decide(state, false, time);
        }
        Assert.IsNull(told, "A world still being built after a warp or a hand-over is not told.");

        for (; told == null && time < 20f; time += STEP)
        {
            told = VehicleSurroundingsReports.Decide(state, false, time);
        }
        Assert.AreEqual(false, told);
        Assert.IsNull(VehicleSurroundingsReports.Decide(state, false, time + 30f * STEP), "No repeats.");
    }

    [TestMethod]
    public void ShortHiccupIsNeverTold()
    {
        VehicleSurroundingsReports.State state = new();
        Assert.AreEqual(true, VehicleSurroundingsReports.Decide(state, true, 0f));

        float time = 0f;
        for (int hiccup = 0; hiccup < 5; hiccup++)
        {
            for (float end = time + VehicleSurroundingsReports.UNSETTLED_SECONDS - 1f; time < end; time += STEP)
            {
                Assert.IsNull(VehicleSurroundingsReports.Decide(state, false, time));
            }
            Assert.IsNull(VehicleSurroundingsReports.Decide(state, true, time += STEP), "Settled again: it was never told otherwise.");
        }
    }

    [TestMethod]
    public void VehicleThatAppearsUnsettledIsToldOnceThatHasLasted()
    {
        // As after a join for every vehicle far from the player
        VehicleSurroundingsReports.State state = new();
        float time = 0f;
        bool? told = null;
        for (; told == null && time < 20f; time += STEP)
        {
            told = VehicleSurroundingsReports.Decide(state, false, time);
        }

        Assert.AreEqual(false, told);
        Assert.IsTrue(time >= VehicleSurroundingsReports.UNSETTLED_SECONDS);
        Assert.AreEqual(true, VehicleSurroundingsReports.Decide(state, true, time), "Becoming settled is told at once.");
    }

    [TestMethod]
    public void VehicleNotObservedForAWhileStartsItsUnsettledTimeOver()
    {
        VehicleSurroundingsReports.State state = new();
        Assert.AreEqual(true, VehicleSurroundingsReports.Decide(state, true, 0f));
        Assert.IsNull(VehicleSurroundingsReports.Decide(state, false, 1f));

        // Inactive for ten seconds, then unsettled again
        Assert.IsNull(VehicleSurroundingsReports.Decide(state, false, 11f));
        Assert.IsNull(VehicleSurroundingsReports.Decide(state, false, 11f + STEP));
    }
}

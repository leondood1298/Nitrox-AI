namespace NitroxClient.GameLogic;

/// <summary>
///     A flare whose object is destroyed is gone for everyone only when it burnt out; a dropped flare whose cell unloads
///     stays in the world.
/// </summary>
[TestClass]
public sealed class FlareBurnoutTest
{
    [TestMethod]
    public void ABurntOutFlareThisGameSimulatesIsReportedDestroyed()
    {
        FlareBurnout.ReportsDestroyed(0f, simulatedHere: true).Should().BeTrue();
    }

    [TestMethod]
    public void AnUnlitFlareWhoseCellUnloadsIsNotReportedDestroyed()
    {
        FlareBurnout.ReportsDestroyed(1800f, simulatedHere: true).Should().BeFalse();
    }

    [TestMethod]
    public void ALitFlareWithEnergyLeftIsNotReportedDestroyed()
    {
        FlareBurnout.ReportsDestroyed(0.5f, simulatedHere: true).Should().BeFalse();
    }

    [TestMethod]
    public void AFlareThatSpentItsEnergyWhileUnloadedIsReportedDestroyed()
    {
        // FlareMetadataProcessor takes the time that passed off the energy, which can go below zero
        FlareBurnout.ReportsDestroyed(-30f, simulatedHere: true).Should().BeTrue();
    }

    [TestMethod]
    public void AFlareAnotherGameSimulatesIsNeverReportedFromHere()
    {
        FlareBurnout.ReportsDestroyed(0f, simulatedHere: false).Should().BeFalse();
    }
}

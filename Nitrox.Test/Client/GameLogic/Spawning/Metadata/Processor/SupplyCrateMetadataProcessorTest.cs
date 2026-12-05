namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

[TestClass]
public sealed class SupplyCrateMetadataProcessorTest
{
    [TestMethod]
    public void ACrateOpenedByAnotherPlayerDuringPlayIsShownOpening()
    {
        Assert.IsTrue(SupplyCrateMetadataProcessor.IsOpenedInSight(true, false));
    }

    [TestMethod]
    public void ACrateLoadedWithItsCellIsShownAlreadyOpen()
    {
        Assert.IsFalse(SupplyCrateMetadataProcessor.IsOpenedInSight(true, true));
    }

    [TestMethod]
    public void ACrateLoadedWhileJoiningIsShownAlreadyOpen()
    {
        Assert.IsFalse(SupplyCrateMetadataProcessor.IsOpenedInSight(false, true));
        Assert.IsFalse(SupplyCrateMetadataProcessor.IsOpenedInSight(false, false));
    }
}

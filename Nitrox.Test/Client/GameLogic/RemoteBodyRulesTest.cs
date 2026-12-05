using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class RemoteBodyRulesTest
{
    [TestMethod]
    public void ABodyDestroyedWhileItsPlayerIsStillThereIsMadeAgain()
    {
        RemoteBodyRules.ShouldRebuild(madeBefore: true, playerRemoved: false).Should().BeTrue();
    }

    [TestMethod]
    public void ThePlayerOfABodyNeverMadeWaitsForTheirEntity()
    {
        RemoteBodyRules.ShouldRebuild(madeBefore: false, playerRemoved: false).Should().BeFalse();
    }

    [TestMethod]
    public void ThePlayerWhoLeftGetsNoBodyAgain()
    {
        RemoteBodyRules.ShouldRebuild(madeBefore: true, playerRemoved: true).Should().BeFalse();
    }
}

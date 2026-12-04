using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Bases;

namespace Nitrox.Test.Client.GameLogic.Bases;

[TestClass]
public sealed class BuildingHandlerTest
{
    private static readonly NitroxId ghostId = new("00000000-0000-0000-0000-000000000541");

    [TestMethod]
    public void AnotherPlayersFinishOfTheGhostThisPlayerFinishedAsTheSameOperationIsTheSameFinish()
    {
        BuildingHandler.IsSameFinish((ghostId, 7), ghostId, 7).Should().BeTrue();
    }

    [TestMethod]
    public void AFinishOfAnotherGhostOrOperationIsNot()
    {
        BuildingHandler.IsSameFinish((ghostId, 7), new NitroxId("00000000-0000-0000-0000-000000000542"), 7).Should().BeFalse();
        BuildingHandler.IsSameFinish((ghostId, 7), ghostId, 8).Should().BeFalse();
    }
}

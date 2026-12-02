using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class PartitionDoorsTest
{
    [TestMethod]
    public void AClosedDoorOpensForAPlayerWithinOneAndAHalfMetres()
    {
        PartitionDoors.OpensFor(1f, 0.2f, 1f, false).Should().BeTrue();
        PartitionDoors.OpensFor(1.2f, 0f, 1f, false).Should().BeFalse();
    }

    [TestMethod]
    public void AnOpenDoorStaysOpenWithinTwoAndAHalfMetres()
    {
        PartitionDoors.OpensFor(2f, 0f, 1f, true).Should().BeTrue();
        PartitionDoors.OpensFor(2f, 0f, 1.6f, true).Should().BeFalse();
    }

    [TestMethod]
    public void APlayerOnAnotherFloorDoesNotOpenIt()
    {
        PartitionDoors.OpensFor(0f, 1f, 0f, false).Should().BeFalse();
        PartitionDoors.OpensFor(0f, -1.5f, 0f, true).Should().BeFalse();
    }
}

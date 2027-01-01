using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class PartitionDoorsTest
{
    [TestMethod]
    [DataRow(1f, 0.2f, 1f, false, true)]
    [DataRow(1.2f, 0f, 1f, false, false)]
    [DataRow(2f, 0f, 1f, true, true)]
    [DataRow(2f, 0f, 1.6f, true, false)]
    // On another floor
    [DataRow(0f, 1f, 0f, false, false)]
    [DataRow(0f, -1.5f, 0f, true, false)]
    public void ADoorOpensWithinOneAndAHalfMetresAndStaysOpenWithinTwoAndAHalf(float dx, float dy, float dz, bool open, bool expected)
    {
        PartitionDoors.OpensFor(dx, dy, dz, open).Should().Be(expected);
    }
}

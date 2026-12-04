using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public class FabricatorsTest
{
    public static IEnumerable<object[]> States =>
    [
        [false, false, false, false],
        [true, false, false, true],
        [false, true, false, true],
        [false, false, true, true],
    ];

    [TestMethod]
    [DynamicData(nameof(States))]
    public void KeepsLock_MenuCraftOrResult_OnlyWhileOneOfThemIsThere(bool opened, bool inProgress, bool hasCraftedItem, bool expected)
    {
        Fabricators.KeepsLock(opened, inProgress, hasCraftedItem).Should().Be(expected);
    }
}

using NitroxClient.GameLogic;
using UnityEngine;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public class EntityCellsTest
{
    // Awake above y = -80 and on the near side of x = 100
    private static bool IsAwakeAt(Vector3 position) => position.y > -80f && position.x < 100f;

    public static IEnumerable<object[]> Moves =>
    [
        [new Vector3(50f, -91f, 7f), new Vector3(0f, -3.8f, 0f), new Vector3(50f, -80f, 7f)],
        [new Vector3(105f, -50f, 0f), new Vector3(2f, -1f, 0f), new Vector3(100f, -47.5f, 0f)],
        [new Vector3(50f, -91f, 7f), Vector3.zero, new Vector3(50f, -91f, 7f)],
        [new Vector3(50f, -200f, 7f), new Vector3(0f, -1f, 0f), new Vector3(50f, -200f, 7f)],
    ];

    [TestMethod]
    [DynamicData(nameof(Moves))]
    public void GetEntryIntoSleep_EntityInSleepingCell_PointWhereItLeftTheAwakeCell(Vector3 position, Vector3 velocity, Vector3 expected)
    {
        Vector3 entry = EntityCells.GetEntryIntoSleep(position, velocity, IsAwakeAt);

        Vector3.Distance(entry, expected).Should().BeLessThan(0.1f);
        IsAwakeAt(entry).Should().BeFalse();
    }
}

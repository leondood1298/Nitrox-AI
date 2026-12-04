using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Test.Model.Subnautica;

[TestClass]
public class AbsoluteEntityCellTest
{
    // position, level, corner of the expected cell
    public static IEnumerable<object[]> Positions =>
    [
        [new NitroxVector3(-659f, -192f, -639f), 0, new NitroxInt3(-672, -192, -640)],
        [new NitroxVector3(-659f, -191.999f, -639f), 0, new NitroxInt3(-672, -192, -640)],
        [new NitroxVector3(-659f, -192.001f, -639f), 0, new NitroxInt3(-672, -208, -640)],
        [new NitroxVector3(-659f, -192.001f, -639f), 1, new NitroxInt3(-672, -224, -640)],
        // Batch lines
        [new NitroxVector3(-0.001f, -88f, 32f), 0, new NitroxInt3(-16, -96, 32)],
        [new NitroxVector3(0f, -88f, 31.999f), 0, new NitroxInt3(0, -96, 16)],
    ];

    [TestMethod]
    [DynamicData(nameof(Positions))]
    public void Constructor_PositionJustUnderACellLine_IsInTheCellUnderIt(NitroxVector3 position, int level, NitroxInt3 expectedCorner)
    {
        new AbsoluteEntityCell(position, level).Position.Should().Be(expectedCorner);
    }
}

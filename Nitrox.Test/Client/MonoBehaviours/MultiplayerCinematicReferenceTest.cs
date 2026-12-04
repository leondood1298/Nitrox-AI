using NitroxClient.MonoBehaviours.CinematicController;

namespace Nitrox.Test.Client.MonoBehaviours;

[TestClass]
public class MultiplayerCinematicReferenceTest
{
    private const string LOADED_HATCH = "BaseCell(Clone)/BaseLargeRoomHatch(Clone)/BaseCorridorHatch/underWater/model/BaseCorridorExteriorCapHatch/hatch_end_anim";
    private const string REUSED_HATCH = "BaseCell(Clone)/BaseLargeRoomHatch/BaseCorridorHatch/underWater/model/BaseCorridorExteriorCapHatch/hatch_end_anim";

    [TestMethod]
    public void GetIdentifierText_PieceLoadedOrReused_SameText()
    {
        Int3 cell = new(2, 0, 1);

        MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, cell).Should().Be(MultiplayerCinematicReference.GetIdentifierText(REUSED_HATCH, cell));
    }

    [TestMethod]
    public void GetIdentifierText_SameKindInTwoCells_DifferentText()
    {
        MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, new Int3(2, 0, 1))
                                     .Should().NotBe(MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, new Int3(6, 0, 1)));
    }

    [TestMethod]
    public void GetIdentifierText_NoBaseCell_PathWithoutClone()
    {
        MultiplayerCinematicReference.GetIdentifierText("model/Lifepod(Clone)/cinematic", null).Should().Be("model/Lifepod/cinematic");
    }
}

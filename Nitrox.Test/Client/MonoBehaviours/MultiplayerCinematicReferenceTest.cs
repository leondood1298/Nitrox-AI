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

        MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, cell, Base.Direction.North)
                                     .Should().Be(MultiplayerCinematicReference.GetIdentifierText(REUSED_HATCH, cell, Base.Direction.North));
    }

    [TestMethod]
    public void GetIdentifierText_TwoFacesOfOneCell_DifferentText()
    {
        Int3 cell = new(3, 1, 2);

        MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, cell, Base.Direction.North)
                                     .Should().NotBe(MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, cell, Base.Direction.South));
    }

    [TestMethod]
    public void GetIdentifierText_SameFaceInTwoCells_DifferentText()
    {
        MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, new Int3(2, 0, 1), Base.Direction.North)
                                     .Should().NotBe(MultiplayerCinematicReference.GetIdentifierText(LOADED_HATCH, new Int3(3, 0, 1), Base.Direction.North));
    }

    [TestMethod]
    public void GetIdentifierText_OutsideABase_PathWithoutClone()
    {
        MultiplayerCinematicReference.GetIdentifierText("model/Lifepod(Clone)/cinematic", null, null).Should().Be("model/Lifepod/cinematic");
    }
}

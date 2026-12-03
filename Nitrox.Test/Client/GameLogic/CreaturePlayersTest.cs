using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class CreaturePlayersTest
{
    [TestMethod]
    public void TheNearestPlayerIsChosenWhicheverGameTheyPlay()
    {
        // This game's player first in the list, another player nearer
        CreaturePlayers.NearestIndex([12f, 3f], [true, true], 20f).Should().Be(1);
    }

    [TestMethod]
    public void APlayerTheBehaviourRefusesIsSkipped()
    {
        CreaturePlayers.NearestIndex([12f, 3f], [true, false], 20f).Should().Be(0);
    }

    [TestMethod]
    public void NobodyOutOfReachIsChosen()
    {
        CreaturePlayers.NearestIndex([12f, 30f], [true, true], 10f).Should().Be(-1);
        CreaturePlayers.NearestIndex([], [], 10f).Should().Be(-1);
    }
}

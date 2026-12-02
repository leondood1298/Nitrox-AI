using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class SharedCreatureSpawnsTest
{
    [TestMethod]
    public void TheNearestPlayerMakesTheCreature()
    {
        Assert.IsTrue(SharedCreatureSpawns.IsNearest(10f, [25f, 80f]));
    }

    [TestMethod]
    public void AFartherPlayerLeavesItToTheNearest()
    {
        Assert.IsFalse(SharedCreatureSpawns.IsNearest(30f, [25f, 80f]));
    }

    [TestMethod]
    public void AloneThePlayerMakesIt()
    {
        Assert.IsTrue(SharedCreatureSpawns.IsNearest(500f, []));
    }

    [TestMethod]
    public void AWarpedInCreatureWarpsOutAtTheSameGameTimeOnAnotherGame()
    {
        // Made 30 s before its end on a game started 100 s ago, at game time 5000
        double warpOutGameTime = SharedCreatureSpawns.GetWarpOutGameTime(130f, 100f, 5000d);
        Assert.AreEqual(5030d, warpOutGameTime);

        // Another game, started 7 s ago, gets it 10 game seconds later
        Assert.AreEqual(27f, SharedCreatureSpawns.GetWarpOutLocalTime(warpOutGameTime, 5010d, 7f), 0.001f);
    }

    [TestMethod]
    public void AWarpedInCreatureWhoseTimePassedWarpsOutAtOnce()
    {
        // Loaded again after a restart, long after its end
        Assert.IsTrue(SharedCreatureSpawns.GetWarpOutLocalTime(5030d, 9000d, 3f) < 3f);
    }

    [TestMethod]
    public void AVoidGhostIsAnnouncedWithAClassIdEveryGameMakesItFromAndReachesEveryGame()
    {
        // Its template has no PrefabIdentifier: it was announced with none, which failed, and stayed in one game
        NitroxId id = new();
        NitroxTransform transform = new(new NitroxVector3(1800f, -250f, -1500f), NitroxQuaternion.Identity, NitroxVector3.One);

        GlobalRootEntity entity = SharedCreatureSpawns.CreateVoidGhostEntity(id, transform, null);

        entity.ClassId.Should().Be(NitroxClassIds.VOID_GHOST_LEVIATHAN);
        entity.Id.Should().Be(id);
        entity.TechType.Should().Be(new NitroxTechType("GhostLeviathan"));
        entity.Level.Should().Be(GlobalRootEntity.GLOBAL_ROOT_LEVEL);
        entity.ParentId.Should().BeNull();
        NitroxClassIds.IsSaved(entity).Should().BeFalse();
    }

    [TestMethod]
    public void PlayersTogetherInTheVoidShareTheCapOfThreeGhosts()
    {
        // Two of the other player's Ghosts and one of this game's around this player
        Assert.IsFalse(SharedCreatureSpawns.MaySpawnVoidGhost([120f, 260f, 80f], 300f, 3));
    }

    [TestMethod]
    public void APlayerFarFromTheOthersGhostsGetsOwnGhosts()
    {
        // The other player's three are beyond the range in which a Ghost stays with its player
        Assert.IsTrue(SharedCreatureSpawns.MaySpawnVoidGhost([650f, 700f, 900f], 300f, 3));
    }

    [TestMethod]
    public void ThePlayerWhoStaysTopsUpWhenTheOtherLeavesWithTheirGhosts()
    {
        // The leaver's ghosts are gone; one left behind with this player is now simulated here
        Assert.IsTrue(SharedCreatureSpawns.MaySpawnVoidGhost([140f, 220f], 300f, 3));
        Assert.IsTrue(SharedCreatureSpawns.MaySpawnVoidGhost([], 0f, 3));
    }

    [TestMethod]
    public void TheJuvenileHasTheSameIdInEveryGame()
    {
        // Tiny differences in where a game has the spawner must not give another id
        Assert.AreEqual(SharedCreatureSpawns.GetJuvenileId(312.2f, -1405.9f, 80.1f), SharedCreatureSpawns.GetJuvenileId(312.3f, -1406.1f, 79.9f));
        Assert.AreNotEqual(SharedCreatureSpawns.GetJuvenileId(312f, -1406f, 80f), SharedCreatureSpawns.GetJuvenileId(0f, -1406f, 80f));
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Who has the world around a vehicle, a Cyclops or a base loaded, and so can simulate it in the background.
/// </summary>
[TestClass]
public sealed class SimulationSurroundingsTest
{
    private static readonly NitroxId rootId = new("00000000-0000-0000-0000-000000000700");
    private static readonly NitroxVector3 rootPosition = new(100f, -20f, 100f);
    private static readonly BuildEntity rootBase = CreateBase(rootId, rootPosition);

    [TestMethod]
    public void PlayerWithinTheRangeInEveryAxisHasTheSurroundingsLoaded()
    {
        Assert.IsTrue(SimulationSurroundings.HasLoaded(CreatePlayer(1, "Near", rootPosition + new NitroxVector3(40f, 40f, -40f)), rootId, rootPosition));
        Assert.IsFalse(SimulationSurroundings.HasLoaded(CreatePlayer(2, "Far", rootPosition + new NitroxVector3(0f, 0f, 50f)), rootId, rootPosition),
            "Measured: a vehicle 57 m from its simulating player hung.");
    }

    [TestMethod]
    public void PlayerStillLoadingHasNothingLoaded()
    {
        Player loading = CreatePlayer(1, "Loading", rootPosition, inTheWorld: false);
        loading.SubRootId = Optional.Of(rootId);

        Assert.IsFalse(SimulationSurroundings.HasLoaded(loading, rootId, rootPosition));
    }

    [TestMethod]
    public void PlayerWhoseGameHasNotSaidWhereItIsHasNothingLoadedByDistance()
    {
        Player joined = CreatePlayer(1, "Joined", rootPosition);
        joined.HasReportedPosition = false;

        Assert.IsFalse(SimulationSurroundings.HasLoaded(joined, rootId, rootPosition), "A new player's position is the origin until the game reports one.");

        joined.SubRootId = Optional.Of(rootId);
        Assert.IsTrue(SimulationSurroundings.HasLoaded(joined, rootId, rootPosition), "Being inside does not depend on the position.");
    }

    [TestMethod]
    public void RadiationLeakIsNotHandedOverBecauseTheServerDoesNotKnowWhereItIs()
    {
        RadiationLeakEntity leak = new(new NitroxId(), 0, null);

        Assert.IsFalse(SimulationSurroundings.IsHandOverRoot(leak, out _));
    }

    [TestMethod]
    public void PlayerInsideTheEntityHasItLoadedWhereverItsOriginIs()
    {
        Player inside = CreatePlayer(1, "Inside", rootPosition + new NitroxVector3(200f, 0f, 0f));
        inside.SubRootId = Optional.Of(rootId);

        Assert.IsTrue(SimulationSurroundings.HasLoaded(inside, rootId, rootPosition));
    }

    [TestMethod]
    public void ReportedNearCellCountsBeyondTheRange()
    {
        Player player = CreatePlayer(1, "Player", rootPosition + new NitroxVector3(60f, 0f, 0f));
        Assert.IsFalse(SimulationSurroundings.HasLoaded(player, rootId, rootPosition));

        player.AddCells([new AbsoluteEntityCell(rootPosition, SimulationSurroundings.CELL_LEVEL)]);
        Assert.IsTrue(SimulationSurroundings.HasLoaded(player, rootId, rootPosition));

        player.ClearVisibleCells();
        player.AddCells([new AbsoluteEntityCell(rootPosition, 1)]);
        Assert.IsFalse(SimulationSurroundings.HasLoaded(player, rootId, rootPosition), "Cells of the larger levels are awake much farther than the game simulates.");
    }

    [TestMethod]
    public void CandidateInsideComesFirstThenTheNearestWhoHasItLoaded()
    {
        Player nearer = CreatePlayer(1, "Nearer", rootPosition + new NitroxVector3(5f, 0f, 0f));
        Player near = CreatePlayer(2, "Near", rootPosition + new NitroxVector3(30f, 0f, 0f));
        Player inside = CreatePlayer(3, "Inside", rootPosition + new NitroxVector3(40f, 0f, 0f));
        inside.SubRootId = Optional.Of(rootId);

        Assert.AreEqual(inside, SimulationSurroundings.ChooseCandidate(rootBase, rootPosition, [near, nearer, inside]));
        Assert.AreEqual(nearer, SimulationSurroundings.ChooseCandidate(rootBase, rootPosition, [near, nearer]));
    }

    [TestMethod]
    public void NoCandidateWhenNobodyHasItLoaded()
    {
        Player far = CreatePlayer(1, "Far", rootPosition + new NitroxVector3(500f, 0f, 0f));
        Player loadingNextToIt = CreatePlayer(2, "Loading", rootPosition, inTheWorld: false);

        Assert.IsNull(SimulationSurroundings.ChooseCandidate(rootBase, rootPosition, [far, loadingNextToIt]));
    }

    [TestMethod]
    public void AfterADisconnectFarPlayersInTheWorldComeBeforeLoadingOnesEachNearestFirst()
    {
        Player farthest = CreatePlayer(1, "Farthest", rootPosition + new NitroxVector3(1000f, 0f, 0f));
        Player loading = CreatePlayer(2, "Loading", rootPosition + new NitroxVector3(10f, 0f, 0f), inTheWorld: false);
        Player far = CreatePlayer(3, "Far", rootPosition + new NitroxVector3(300f, 0f, 0f));
        Player near = CreatePlayer(4, "Near", rootPosition + new NitroxVector3(20f, 0f, 0f));
        Player inside = CreatePlayer(5, "Inside", rootPosition + new NitroxVector3(40f, 0f, 0f));
        inside.SubRootId = Optional.Of(rootId);

        CollectionAssert.AreEqual(new[] { inside, near, far, farthest, loading },
            SimulationSurroundings.OrderForDisconnect(rootBase, rootPosition, [farthest, loading, far, near, inside]));
    }

    [TestMethod]
    public void RootOfAPowerSourceIsItsBaseAndPlayersAreNoRoot()
    {
        EntityRegistry registry = new(NullLogger<EntityRegistry>.Instance);
        BuildEntity builtBase = CreateBase(rootId, rootPosition);
        ModuleEntity solarPanel = ModuleEntity.MakeEmpty();
        solarPanel.Id = new NitroxId();
        solarPanel.ParentId = rootId;
        registry.AddEntity(builtBase);
        registry.AddEntity(solarPanel);

        Assert.IsTrue(SimulationSurroundings.TryGetRoot(registry, solarPanel, out GlobalRootEntity? root, out NitroxVector3 position));
        Assert.AreSame(builtBase, root);
        Assert.AreEqual(rootPosition, position);

        PlayerEntity playerEntity = new(new NitroxTransform(rootPosition, NitroxQuaternion.Identity, NitroxVector3.One), 0, "player", false, new NitroxId(), new NitroxTechType("Player"), null, null, []);
        Assert.IsFalse(SimulationSurroundings.TryGetRoot(registry, playerEntity, out _, out _));
    }

    [TestMethod]
    public void LogNamesTheClauseThatCountedThePlayerAsHavingItLoaded()
    {
        Player inBox = CreatePlayer(1, "Box", rootPosition + new NitroxVector3(20f, 0f, 0f));
        Player byCell = CreatePlayer(2, "Cell", rootPosition + new NitroxVector3(60f, 0f, 0f));
        byCell.AddCells([new AbsoluteEntityCell(rootPosition, SimulationSurroundings.CELL_LEVEL)]);
        Player inside = CreatePlayer(3, "Inside", rootPosition + new NitroxVector3(300f, 0f, 0f));
        inside.SubRootId = Optional.Of(rootId);
        Player far = CreatePlayer(4, "Far", rootPosition + new NitroxVector3(300f, 0f, 0f));

        Assert.AreEqual("box", SimulationSurroundings.DescribeLoaded(inBox, rootBase, rootPosition));
        Assert.AreEqual("cell", SimulationSurroundings.DescribeLoaded(byCell, rootBase, rootPosition));
        Assert.AreEqual("inside", SimulationSurroundings.DescribeLoaded(inside, rootBase, rootPosition));
        Assert.AreEqual("none", SimulationSurroundings.DescribeLoaded(far, rootBase, rootPosition));
    }

    [TestMethod]
    public void CyclopsIsAwakeOnlyWithinTheGamesFreezeDistance()
    {
        // The game holds the Cyclops still from 48 m of the camera; the reported cell no longer counts for it
        VehicleEntity cyclops = new(new NitroxId(), 0f, new NitroxTransform(rootPosition, NitroxQuaternion.Identity, NitroxVector3.One), "cyclops-class-id", false, rootId,
            new NitroxTechType("Cyclops"), null);
        Player near = CreatePlayer(1, "Near", rootPosition + new NitroxVector3(30f, 0f, 0f));
        Player atFifty = CreatePlayer(2, "AtFifty", rootPosition + new NitroxVector3(50f, 0f, 0f));
        atFifty.AddCells([new AbsoluteEntityCell(rootPosition, SimulationSurroundings.CELL_LEVEL)]);
        Player diagonal = CreatePlayer(3, "Diagonal", rootPosition + new NitroxVector3(40f, 0f, 40f));
        Player inside = CreatePlayer(4, "Inside", rootPosition + new NitroxVector3(500f, 0f, 0f));
        inside.SubRootId = Optional.Of(rootId);

        Assert.IsTrue(SimulationSurroundings.HasLoaded(near, cyclops, rootPosition));
        Assert.IsFalse(SimulationSurroundings.HasLoaded(atFifty, cyclops, rootPosition), "Measured: held still by its holder's game from 50 m.");
        Assert.IsFalse(SimulationSurroundings.HasLoaded(diagonal, cyclops, rootPosition), "The game measures the straight distance, 57 m here.");
        Assert.IsTrue(SimulationSurroundings.HasLoaded(inside, cyclops, rootPosition));
        Assert.AreEqual("near", SimulationSurroundings.DescribeLoaded(near, cyclops, rootPosition));
    }

    [TestMethod]
    public void CyclopsHighAboveTheWaterIsNeverFrozen()
    {
        NitroxVector3 high = new(0f, SimulationSurroundings.CYCLOPS_FREEZE_DISTANCE / 2f + 1f, 0f);
        VehicleEntity cyclops = new(new NitroxId(), 0f, new NitroxTransform(high, NitroxQuaternion.Identity, NitroxVector3.One), "cyclops-class-id", false, new NitroxId(),
            new NitroxTechType("Cyclops"), null);

        Assert.IsTrue(SimulationSurroundings.HasLoaded(CreatePlayer(1, "Far", high + new NitroxVector3(500f, 0f, 0f)), cyclops, high));
    }

    internal static BuildEntity CreateBase(NitroxId id, NitroxVector3 position)
    {
        BuildEntity builtBase = BuildEntity.MakeEmpty();
        builtBase.Id = id;
        builtBase.Transform = new NitroxTransform(position, NitroxQuaternion.Identity, NitroxVector3.One);
        return builtBase;
    }

    internal static Player CreatePlayer(ushort sessionId, string name, NitroxVector3 position, bool inTheWorld = true) => new(
        (PeerId)(uint)sessionId,
        (SessionId)sessionId,
        name,
        false,
        null,
        position,
        NitroxQuaternion.Identity,
        new NitroxId($"00000000-0000-0000-0001-{sessionId:D12}"),
        Optional.Empty,
        Perms.PLAYER,
        new PlayerStatsData(45f, 45f, 100f, 100f, 100f, 0f),
        SubnauticaGameMode.SURVIVAL,
        Array.Empty<NitroxTechType>(),
        Array.Empty<Optional<NitroxId>>(),
        new Dictionary<string, NitroxId>(),
        new Dictionary<string, float>(),
        new Dictionary<string, PingInstancePreference>(),
        new List<int>(),
        false,
        false)
    {
        HasFinishedInitialSync = inTheWorld,
        HasReportedPosition = true
    };
}

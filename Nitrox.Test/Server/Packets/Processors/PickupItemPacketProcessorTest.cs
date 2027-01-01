using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A supply crate's item is a child entity of the crate; it has to leave the crate on the server when it is taken.
/// </summary>
[TestClass]
public sealed class PickupItemPacketProcessorTest
{
    private const string BATTERY_CRATE_CLASS_ID = "580154dd-b2a3-4da1-be14-9a22e20385c8";
    private const string BATTERY_CLASS_ID = "d4bfebc0-a5e6-47d3-b4a7-d5e47f614ed6";

    [TestMethod]
    public async Task AnItemTakenFromACrateIsNoLongerInTheCrate()
    {
        TwoPlayerScenario scenario = new();
        PickupItemPacketProcessor processor = CreateProcessor(scenario);

        PlaceholderGroupWorldEntity crate = new(new NitroxTransform(new NitroxVector3(10, -20, 30), NitroxQuaternion.Identity, NitroxVector3.One), 0, BATTERY_CRATE_CLASS_ID, true,
            new NitroxId(), new NitroxTechType("None"), new SupplyCrateMetadata(true, false, 0), null, [], 0);
        PrefabPlaceholderEntity item = new(new NitroxTransform(new NitroxVector3(0, 0.3f, 0), NitroxQuaternion.Identity, NitroxVector3.One), 0, BATTERY_CLASS_ID, true,
            new NitroxId(), new NitroxTechType("Battery"), null, crate.Id, [], 0);
        crate.ChildEntities.Add(item);
        scenario.EntityRegistry.AddOrUpdate(crate);
        scenario.EntityRegistry.AddOrUpdate(item);

        InventoryItemEntity taken = new(item.Id, BATTERY_CLASS_ID, new NitroxTechType("Battery"), null, scenario.PlayerA.GameObjectId, []);
        await processor.Process(scenario.Context(scenario.PlayerA), new PickupItem(taken));

        crate.ChildEntities.Should().BeEmpty();
        crate.Metadata.Should().BeOfType<SupplyCrateMetadata>().Which.Open.Should().BeTrue();
        scenario.EntityRegistry.GetEntityById(item.Id).Value.Should().BeSameAs(taken);
    }

    [TestMethod]
    public async Task AnItemALoadingPlayerPicksUpReachesTheOthersWithThePlayerNotBefore()
    {
        TwoPlayerScenario scenario = new();
        PickupItemPacketProcessor processor = CreateProcessor(scenario);
        scenario.PlayerB.HasFinishedInitialSync = false;
        InventoryItemEntity startingItem = new(new NitroxId(), "water", new NitroxTechType("FilteredWater"), null, scenario.PlayerB.GameObjectId, []);

        await processor.Process(scenario.Context(scenario.PlayerB), new PickupItem(startingItem));

        // Alice's client does not know Bob's body yet: it gets the item with Bob's announcement, which carries the body
        scenario.SentToOthersOf<SpawnEntities>(scenario.PlayerB).Should().BeEmpty();
        scenario.EntityRegistry.GetEntityById(scenario.PlayerB.GameObjectId).Value.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(startingItem);
    }

    private static PickupItemPacketProcessor CreateProcessor(TwoPlayerScenario scenario) =>
        new(scenario.EntityRegistry, scenario.WorldEntityManager, scenario.Ownership);
}

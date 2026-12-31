using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.Helper;
using ServerPlayer = Nitrox.Server.Subnautica.Models.Player;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class BatterySlotChangedProcessorTest
{
    private const string SLOT = "BatterySlot";

    private ItemClaimScenario scenario = null!;
    private BatterySlotChangedProcessor processor = null!;

    [TestInitialize]
    public void Init()
    {
        scenario = new ItemClaimScenario();
        processor = new BatterySlotChangedProcessor(scenario.EntityRegistry, scenario.ItemClaims, NullLogger<BatterySlotChangedProcessor>.Instance);
    }

    [TestMethod]
    public async Task ASwapPutsTheNewBatteryInTheSlotAndTheOldOneInTheInventory()
    {
        InstalledBatteryEntity old = AddInstalled();
        InventoryItemEntity carried = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        await Send(scenario.PlayerA, old.Id, carried.Id);

        InstalledBattery().Id.Should().Be(carried.Id);
        scenario.EntityRegistry.GetEntityById(old.Id).Value.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        scenario.SentToOthersOf<BatterySlotChanged>(scenario.PlayerA).Should().ContainSingle();
    }

    [TestMethod]
    public async Task OfTwoPlayersTakingTheSameBatteryOutTheFirstGetsIt()
    {
        InstalledBatteryEntity battery = AddInstalled();

        await Send(scenario.PlayerA, battery.Id, null);
        await Send(scenario.PlayerB, battery.Id, null);

        scenario.EntityRegistry.GetEntityById(battery.Id).Value.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        scenario.SentTo<ItemClaimLost>(scenario.PlayerB).Single().WinnerName.Should().Be("Alice");
        scenario.SentToOthersOf<BatterySlotChanged>(scenario.PlayerB).Should().BeEmpty();
    }

    [TestMethod]
    public async Task OfTwoPlayersFillingTheSameSlotTheFirstBatteryStaysIn()
    {
        InventoryItemEntity first = scenario.AddItemIn(scenario.PlayerA.GameObjectId);
        InventoryItemEntity second = scenario.AddItemIn(scenario.PlayerB.GameObjectId);

        await Send(scenario.PlayerA, null, first.Id);
        await Send(scenario.PlayerB, null, second.Id);

        InstalledBattery().Id.Should().Be(first.Id);
        scenario.EntityRegistry.GetEntityById(second.Id).Value.ParentId.Should().Be(scenario.PlayerB.GameObjectId);
        scenario.SentTo<SpawnEntities>(scenario.PlayerB).Single().Entities.Single().Id.Should().Be(second.Id);
        scenario.SentToOthersOf<BatterySlotChanged>(scenario.PlayerB).Should().BeEmpty();
    }

    [TestMethod]
    public async Task ASwapOfABatteryAnotherPlayerJustTookStillFillsTheSlot()
    {
        InstalledBatteryEntity old = AddInstalled();
        InventoryItemEntity carried = scenario.AddItemIn(scenario.PlayerB.GameObjectId);

        await Send(scenario.PlayerA, old.Id, null);
        await Send(scenario.PlayerB, old.Id, carried.Id);

        InstalledBattery().Id.Should().Be(carried.Id);
        scenario.EntityRegistry.GetEntityById(old.Id).Value.ParentId.Should().Be(scenario.PlayerA.GameObjectId);
        BatterySlotChanged relayed = scenario.SentToOthersOf<BatterySlotChanged>(scenario.PlayerB).Single();
        relayed.RemovedBatteryId.Should().BeNull("the first player keeps the battery they took");
        relayed.InstalledBattery!.Id.Should().Be(carried.Id);
    }

    private InstalledBatteryEntity AddInstalled()
    {
        InstalledBatteryEntity battery = new("", SLOT, new NitroxId(), new NitroxTechType("PowerCell"), null, scenario.Locker.Id, []);
        scenario.EntityRegistry.AddOrUpdate(battery);
        return battery;
    }

    private InstalledBatteryEntity InstalledBattery() => scenario.Locker.ChildEntities.OfType<InstalledBatteryEntity>().Should().ContainSingle().Subject;

    private Task Send(ServerPlayer player, NitroxId? removedId, NitroxId? installedId)
    {
        InventoryItemEntity? removed = removedId == null ? null : new InventoryItemEntity(removedId, "cell", new NitroxTechType("PowerCell"), null, player.GameObjectId, []);
        InstalledBatteryEntity? installed = installedId == null ? null : new InstalledBatteryEntity("", SLOT, installedId, new NitroxTechType("PowerCell"), null, scenario.Locker.Id, []);
        return processor.Process(scenario.Context(player), new BatterySlotChanged(scenario.Locker.Id, SLOT, removedId, removed, installed));
    }
}

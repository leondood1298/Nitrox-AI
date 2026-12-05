using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class EntityDestroyedPacketProcessorTest
{
    [TestMethod]
    public async Task APlayerCannotDestroyAnItemAnotherPlayerHolds()
    {
        ItemClaimScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        InventoryItemEntity item = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        // Bob's game ate the item before it heard that Alice got it first
        await processor.Process(scenario.Context(scenario.PlayerB), new EntityDestroyed(item.Id));

        scenario.EntityRegistry.GetEntityById(item.Id).HasValue.Should().BeTrue();
        scenario.SentTo<SpawnEntities>(scenario.PlayerB).Single().Entities.Single().Id.Should().Be(item.Id);
    }

    [TestMethod]
    public async Task APlayerDestroysTheirOwnItem()
    {
        ItemClaimScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        InventoryItemEntity item = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(item.Id));

        scenario.EntityRegistry.GetEntityById(item.Id).HasValue.Should().BeFalse();
    }

    [TestMethod]
    public async Task ACreatureDestroyedByItsDeathIsRemovedForPlayersTheServerDoesNotSeeNearIt()
    {
        ItemClaimScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        WorldEntity floater = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Floater"), 0, "floater", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(floater);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(floater.Id));

        scenario.SentTo<EntityDestroyed>(scenario.PlayerB).Should().ContainSingle();
    }

    [TestMethod]
    public async Task AnItemThatDoesNotMoveIsOnlyRemovedForPlayersWhoSeeIt()
    {
        ItemClaimScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        WorldEntity outcrop = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("LimestoneChunk"), 0, "outcrop", true, new NitroxId(),
                                  null);
        scenario.EntityRegistry.AddOrUpdate(outcrop);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(outcrop.Id));

        scenario.SentTo<EntityDestroyed>(scenario.PlayerB).Should().BeEmpty();
    }

    [TestMethod]
    public async Task ACorpseEatenRightAfterItsDeathIsRemovedForTheOtherPlayersOnce()
    {
        ItemClaimScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        WorldEntity biter = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Biter"), 0, "biter", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(biter);
        RemoveCreatureCorpseProcessor corpseProcessor = new(scenario.PacketSender, scenario.Players.PlayerManager, CreateEntitySimulation(scenario), scenario.WorldEntityManager,
                                                            scenario.ScannerRoomManager, scenario.EntityRegistry, NullLogger<RemoveCreatureCorpseProcessor>.Instance);
        await corpseProcessor.Process(scenario.Context(scenario.PlayerA), new RemoveCreatureCorpse(biter.Id, new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity));

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(biter.Id));
        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(biter.Id));
        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(new NitroxId()));

        scenario.SentToOthersOf<EntityDestroyed>(scenario.PlayerA).Should().ContainSingle().Which.Id.Should().Be(biter.Id);
    }

    private static EntitySimulation CreateEntitySimulation(ItemClaimScenario scenario) =>
        new(scenario.PacketSender, scenario.EntityRegistry, scenario.WorldEntityManager, scenario.Ownership, scenario.Players.PlayerManager, scenario.ScannerRoomManager,
            NullLogger<EntitySimulation>.Instance);

    private static EntityDestroyedPacketProcessor CreateProcessor(ItemClaimScenario scenario)
    {
        EntitySimulation entitySimulation = new(scenario.PacketSender, scenario.EntityRegistry, scenario.WorldEntityManager, scenario.Ownership, scenario.Players.PlayerManager,
            scenario.ScannerRoomManager, NullLogger<EntitySimulation>.Instance);
        return new EntityDestroyedPacketProcessor(scenario.Players.PlayerManager, entitySimulation, scenario.WorldEntityManager, scenario.ScannerRoomManager, scenario.EntityRegistry,
            scenario.ItemClaims, scenario.Ownership, NullLogger<EntityDestroyedPacketProcessor>.Instance);
    }

    [TestMethod]
    public void VehicleDestructionLineNamesTheSenderAndWhetherItSimulatedTheVehicle()
    {
        VehicleEntity seamoth = new(null, 0f, new NitroxTransform(new NitroxVector3(-274, -188, 11), NitroxQuaternion.Identity, NitroxVector3.One), "classId", false,
                                    new NitroxId(), new NitroxTechType("Seamoth"), null);

        string byHolder = EntityDestroyedPacketProcessor.DescribeVehicleDestruction(seamoth, "botA", "botA");
        string byOther = EntityDestroyedPacketProcessor.DescribeVehicleDestruction(seamoth, "botA", "botB");
        string byNobody = EntityDestroyedPacketProcessor.DescribeVehicleDestruction(seamoth, "botA", null);

        byHolder.Should().Contain("destroyed by botA (simulated by the sender)").And.Contain("Seamoth");
        byOther.Should().Contain("destroyed by botA (simulated by botB)");
        byNobody.Should().Contain("(simulated by nobody)");
    }
}

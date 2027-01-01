using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class EntityDestroyedPacketProcessorTest
{
    [TestMethod]
    public async Task APlayerDestroysTheirOwnItem()
    {
        TwoPlayerScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        InventoryItemEntity item = scenario.AddItemIn(scenario.PlayerA.GameObjectId);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(item.Id));

        scenario.EntityRegistry.GetEntityById(item.Id).HasValue.Should().BeFalse();
    }

    [TestMethod]
    public async Task ACreatureDestroyedByItsDeathIsRemovedForPlayersTheServerDoesNotSeeNearIt()
    {
        TwoPlayerScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        WorldEntity floater = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Floater"), 0, "floater", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(floater);

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(floater.Id));

        scenario.SentTo<EntityDestroyed>(scenario.PlayerB).Should().ContainSingle();
    }

    [TestMethod]
    public async Task AnItemThatDoesNotMoveIsOnlyRemovedForPlayersWhoSeeIt()
    {
        TwoPlayerScenario scenario = new();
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
        TwoPlayerScenario scenario = new();
        EntityDestroyedPacketProcessor processor = CreateProcessor(scenario);
        WorldEntity biter = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Biter"), 0, "biter", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(biter);
        RemoveCreatureCorpseProcessor corpseProcessor = new(scenario.PacketSender, scenario.Players.PlayerManager, scenario.EntitySimulation, scenario.WorldEntityManager,
                                                            scenario.EntityRegistry, NullLogger<RemoveCreatureCorpseProcessor>.Instance);
        await corpseProcessor.Process(scenario.Context(scenario.PlayerA), new RemoveCreatureCorpse(biter.Id, new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity));

        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(biter.Id));
        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(biter.Id));
        await processor.Process(scenario.Context(scenario.PlayerA), new EntityDestroyed(new NitroxId()));

        scenario.SentToOthersOf<EntityDestroyed>(scenario.PlayerA).Should().ContainSingle().Which.Id.Should().Be(biter.Id);
    }

    private static EntityDestroyedPacketProcessor CreateProcessor(TwoPlayerScenario scenario)
    {
        return new EntityDestroyedPacketProcessor(scenario.Players.PlayerManager, scenario.EntitySimulation, scenario.WorldEntityManager);
    }
}

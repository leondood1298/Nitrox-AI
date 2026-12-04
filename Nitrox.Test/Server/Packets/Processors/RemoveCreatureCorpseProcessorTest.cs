using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class RemoveCreatureCorpseProcessorTest
{
    [TestMethod]
    public async Task Process_CreatureInTheWorld_RemovesItForEveryone()
    {
        ItemClaimScenario scenario = new();
        WorldEntity peeper = AddPeeper(scenario);

        await CreateProcessor(scenario).Process(scenario.Context(scenario.PlayerA), Corpse(peeper.Id));

        scenario.EntityRegistry.GetEntityById(peeper.Id).HasValue.Should().BeFalse();
        scenario.SentToOthersOf<RemoveCreatureCorpse>(scenario.PlayerA).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Process_CreaturePickedUpBeforeItsDeathArrived_StaysTheItemOfWhoPickedItUp()
    {
        ItemClaimScenario scenario = new();
        WorldEntity peeper = AddPeeper(scenario);
        scenario.EntityRegistry.AddOrUpdate(ItemClaimScenario.InInventoryOf(peeper.Id, scenario.PlayerB));

        await CreateProcessor(scenario).Process(scenario.Context(scenario.PlayerA), Corpse(peeper.Id));

        scenario.EntityRegistry.GetEntityById(peeper.Id).Value.Should().BeOfType<InventoryItemEntity>();
        scenario.SentToOthersOf<RemoveCreatureCorpse>(scenario.PlayerA).Should().BeEmpty();
    }

    private static WorldEntity AddPeeper(ItemClaimScenario scenario)
    {
        WorldEntity peeper = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Peeper"), 0, "peeper", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(peeper);
        return peeper;
    }

    private static RemoveCreatureCorpse Corpse(NitroxId id) => new(id, new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity);

    private static RemoveCreatureCorpseProcessor CreateProcessor(ItemClaimScenario scenario)
    {
        EntitySimulation entitySimulation = new(scenario.PacketSender, scenario.EntityRegistry, scenario.WorldEntityManager, scenario.Ownership, scenario.Players.PlayerManager,
            scenario.ScannerRoomManager, NullLogger<EntitySimulation>.Instance);
        return new RemoveCreatureCorpseProcessor(scenario.PacketSender, scenario.Players.PlayerManager, entitySimulation, scenario.WorldEntityManager, scenario.ScannerRoomManager,
            scenario.EntityRegistry, NullLogger<RemoveCreatureCorpseProcessor>.Instance);
    }
}

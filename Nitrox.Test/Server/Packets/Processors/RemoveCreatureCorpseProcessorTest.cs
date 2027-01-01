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
public class RemoveCreatureCorpseProcessorTest
{
    [TestMethod]
    public async Task Process_CreatureInTheWorld_RemovesItForEveryone()
    {
        TwoPlayerScenario scenario = new();
        WorldEntity peeper = AddPeeper(scenario);

        await CreateProcessor(scenario).Process(scenario.Context(scenario.PlayerA), Corpse(peeper.Id));

        scenario.EntityRegistry.GetEntityById(peeper.Id).HasValue.Should().BeFalse();
        scenario.SentToOthersOf<RemoveCreatureCorpse>(scenario.PlayerA).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Process_CreaturePickedUpBeforeItsDeathArrived_StaysTheItemOfWhoPickedItUp()
    {
        TwoPlayerScenario scenario = new();
        WorldEntity peeper = AddPeeper(scenario);
        scenario.EntityRegistry.AddOrUpdate(TwoPlayerScenario.InInventoryOf(peeper.Id, scenario.PlayerB));

        await CreateProcessor(scenario).Process(scenario.Context(scenario.PlayerA), Corpse(peeper.Id));

        scenario.EntityRegistry.GetEntityById(peeper.Id).Value.Should().BeOfType<InventoryItemEntity>();
        scenario.SentToOthersOf<RemoveCreatureCorpse>(scenario.PlayerA).Should().BeEmpty();
    }

    [TestMethod]
    public async Task Process_IdOfAVehicle_LeavesTheVehicle()
    {
        TwoPlayerScenario scenario = new();
        VehicleEntity seamoth = new(null, 0f, new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), "classId", false,
                                    new NitroxId(), new NitroxTechType("Seamoth"), null);
        scenario.EntityRegistry.AddOrUpdate(seamoth);

        await CreateProcessor(scenario).Process(scenario.Context(scenario.PlayerA), Corpse(seamoth.Id));

        scenario.EntityRegistry.GetEntityById(seamoth.Id).HasValue.Should().BeTrue();
    }

    [TestMethod]
    public async Task Process_PlaceNotFinite_LeavesTheCreature()
    {
        TwoPlayerScenario scenario = new();
        WorldEntity peeper = AddPeeper(scenario);

        await CreateProcessor(scenario).Process(scenario.Context(scenario.PlayerA), new RemoveCreatureCorpse(peeper.Id, new NitroxVector3(float.NaN, 0, 0), NitroxQuaternion.Identity));

        scenario.EntityRegistry.GetEntityById(peeper.Id).HasValue.Should().BeTrue();
    }

    [TestMethod]
    public void MayBeCreature_LivingFishReleasedInABase_IsAllowed()
    {
        GlobalRootEntity released = new(new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), 0, "classId", false, new NitroxId(),
                                        new NitroxTechType("Peeper"), null, null, []);

        RemoveCreatureCorpseProcessor.MayBeCreature(released).Should().BeTrue();
    }

    private static WorldEntity AddPeeper(TwoPlayerScenario scenario)
    {
        WorldEntity peeper = new(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("Peeper"), 0, "peeper", true, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(peeper);
        return peeper;
    }

    private static RemoveCreatureCorpse Corpse(NitroxId id) => new(id, new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity);

    private static RemoveCreatureCorpseProcessor CreateProcessor(TwoPlayerScenario scenario)
    {
        return new RemoveCreatureCorpseProcessor(scenario.PacketSender, scenario.Players.PlayerManager, scenario.EntitySimulation, scenario.WorldEntityManager, scenario.EntityRegistry, NullLogger<RemoveCreatureCorpseProcessor>.Instance);
    }
}

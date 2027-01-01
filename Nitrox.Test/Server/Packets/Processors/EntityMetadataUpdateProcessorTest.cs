using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities.Spawning;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class EntityMetadataUpdateProcessorTest
{
    private static readonly NitroxTechType quartz = new("Quartz");
    private static readonly NitroxTechType titanium = new("Titanium");

    private ConnectedPlayers players;
    private EntityRegistry entityRegistry;
    private SimulationOwnershipData simulationOwnershipData;
    private EntityMetadataUpdateProcessor processor;
    private IPacketSender packetSender;
    private Player simulator;
    private Player otherPlayer;
    private Player thirdPlayer;

    [TestInitialize]
    public void Init()
    {
        players = new ConnectedPlayers();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        simulationOwnershipData = new SimulationOwnershipData();
        packetSender = Substitute.For<IPacketSender>();
        WorldEntityManager worldEntityManager = new(packetSender, entityRegistry, null!, players.PlayerManager, null!, NullLogger<WorldEntityManager>.Instance, new SpawnedBatches());
        EntitySimulation entitySimulation = new(packetSender, entityRegistry, worldEntityManager, simulationOwnershipData, players.PlayerManager, NullLogger<EntitySimulation>.Instance);
        processor = new EntityMetadataUpdateProcessor(players.PlayerManager, entityRegistry, simulationOwnershipData,
            worldEntityManager, entitySimulation, new ItemClaims(entityRegistry, players.PlayerManager, TimeProvider.System), NullLogger<EntityMetadataUpdateProcessor>.Instance);
        simulator = players.Connect("Simulator");
        otherPlayer = players.Connect("Other");
        thirdPlayer = players.Connect("Third");
    }

    [TestMethod]
    public async Task AThermalPlantsPowerIsStoredUnlessItComesWithALowerTemperature()
    {
        ModuleEntity plant = AddSource(new ThermalPlantMetadata(40f, 120f), simulator);

        await Send(otherPlayer, plant, new ThermalPlantMetadata(39f, 10f));

        Assert.AreEqual(120f, ((ThermalPlantMetadata)plant.Metadata).Power);
        Assert.AreEqual(0, packetSender.ReceivedCalls().Count());

        await Send(simulator, plant, new ThermalPlantMetadata(40f, 121f));

        Assert.AreEqual(121f, ((ThermalPlantMetadata)plant.Metadata).Power);
        Assert.AreEqual(1, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, otherPlayer).Count);
    }

    [TestMethod]
    public async Task FabricatorStateIsStoredOnTheFabricatorAndSentToTheOthers()
    {
        PathBasedChildEntity fabricator = new("fabricator", new NitroxId(), null, null, null, []);
        entityRegistry.AddEntity(fabricator);
        CrafterMetadata crafting = new(new NitroxTechType("MapRoomHUDChip"), 12.5f, 4f, 1, 0);

        await Send(otherPlayer, fabricator, crafting);

        Assert.AreSame(crafting, fabricator.Metadata);
        Assert.AreSame(crafting, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, simulator).Single().NewValue);
        Assert.AreSame(crafting, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, thirdPlayer).Single().NewValue);
        Assert.AreEqual(0, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, otherPlayer).Count);
    }

    [TestMethod]
    public async Task ASecondCraftOnABusyFabricatorIsAnsweredWithTheRunningOne()
    {
        PathBasedChildEntity fabricator = new("fabricator", new NitroxId(), null, null, null, []);
        entityRegistry.AddEntity(fabricator);
        CrafterMetadata first = new(titanium, 12.5f, 4f, 1, -1);
        await Send(simulator, fabricator, first);
        packetSender.ClearReceivedCalls();

        await Send(otherPlayer, fabricator, new CrafterMetadata(quartz, 13f, 4f, 1, -1));

        Assert.AreSame(first, fabricator.Metadata);
        Assert.AreSame(first, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, otherPlayer).Single().NewValue);
        Assert.AreEqual(0, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, thirdPlayer).Count);
    }

    [TestMethod]
    public async Task FirstAnswerAboutATimeCapsuleIsKeptAndSentToTheOthers()
    {
        WorldEntity capsule = AddWorldTimeCapsule();
        TimeCapsuleMetadata answer = new(true, "instance-1", "content-1", "Hi", "From the surface", "a.jpg",
                                         [new TimeCapsuleMetadata.Item(titanium, false, NitroxTechType.None, 0f)]);

        await Send(otherPlayer, capsule, answer);

        Assert.AreSame(answer, capsule.Metadata);
        Assert.AreSame(answer, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, simulator).Single().NewValue);
        Assert.AreSame(answer, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, thirdPlayer).Single().NewValue);
        Assert.AreEqual(0, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, otherPlayer).Count);
    }

    [TestMethod]
    public async Task AnOlderLaserCutDoesNotCloseWhatIsOpen()
    {
        WorldEntity door = AddWorldTimeCapsule();
        StarshipDoorMetadata cutOpen = new(true, false, false, 450f);
        await Send(simulator, door, cutOpen);

        await Send(otherPlayer, door, new StarshipDoorMetadata(true, false, true, 449.5f));

        Assert.AreSame(cutOpen, door.Metadata);
    }

    [TestMethod]
    public async Task SpotWithoutATimeCapsuleStaysWithoutForEverybody()
    {
        WorldEntity capsule = AddWorldTimeCapsule();
        TimeCapsuleMetadata none = TimeCapsuleMetadata.Empty();
        await Send(otherPlayer, capsule, none);
        packetSender.ClearReceivedCalls();

        await Send(simulator, capsule, new TimeCapsuleMetadata(true, "instance-2", "content-2", "Other", "", "", []));

        Assert.AreSame(none, capsule.Metadata);
    }

    [TestMethod]
    public async Task AGameThatRolledAnotherSizeForACreatureIsToldTheKeptOne()
    {
        WorldEntity stalker = AddVisibleWorldEntity(new StalkerMetadata(Optional.Empty, 0d, CreatureMetadata.UNDECIDED).WithSize(0.1f));
        Assert.IsTrue(simulationOwnershipData.TryAcquire(stalker.Id, simulator, SimulationLockType.TRANSIENT));

        await Send(simulator, stalker, new CreatureInfectionMetadata(CreatureMetadata.UNDECIDED).WithSize(0.4f));

        Assert.AreEqual(0.1f, ((CreatureMetadata)stalker.Metadata).Size);
        Assert.AreEqual(0.1f, ((CreatureMetadata)ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, simulator).Single().NewValue).Size);
    }

    [TestMethod]
    public async Task AKeypadsUnlockIsKeptOnItsEntityForPlayersWhoJoinLaterAndSentToTheOthers()
    {
        WorldEntity keypadGroup = AddVisibleWorldEntity(null);

        await Send(simulator, keypadGroup, new KeypadMetadata(true));

        Assert.IsTrue(((KeypadMetadata)keypadGroup.Metadata).Unlocked);
        Assert.IsTrue(((KeypadMetadata)ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, otherPlayer).Single().NewValue).Unlocked);
        Assert.AreEqual(0, ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, simulator).Count);
    }

    private WorldEntity AddVisibleWorldEntity(EntityMetadata metadata)
    {
        WorldEntity entity = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, NitroxTechType.None, 0, "entity", true, new NitroxId(), null);
        entity.Metadata = metadata;
        entityRegistry.AddEntity(entity);
        foreach (Player player in new[] { simulator, otherPlayer, thirdPlayer })
        {
            player.OutOfCellVisibleEntities.Add(entity.Id);
        }
        return entity;
    }

    private WorldEntity AddWorldTimeCapsule()
    {
        WorldEntity capsule = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, NitroxTechType.None, 0, "time-capsule", true, new NitroxId(), null);
        entityRegistry.AddEntity(capsule);
        // Every player is near the capsule
        foreach (Player player in new[] { simulator, otherPlayer, thirdPlayer })
        {
            player.OutOfCellVisibleEntities.Add(capsule.Id);
        }
        return capsule;
    }

    [TestMethod]
    public async Task VehiclesDockedInADestroyedCyclopsAreDestroyedWithIt()
    {
        VehicleEntity cyclops = AddCyclops(new CyclopsMetadata(false, false, false, true, 1, 100f, false), simulator);
        PathBasedChildEntity dock = new("DockingBay", new NitroxId(), null, null, cyclops.Id, []);
        entityRegistry.AddEntity(dock);
        entityRegistry.ReparentEntity(dock, cyclops);
        VehicleEntity seamoth = new(null, 0f, new NitroxTransform(), "", false, new NitroxId(), new NitroxTechType("Seamoth"), null);
        entityRegistry.AddEntity(seamoth);
        entityRegistry.ReparentEntity(seamoth, dock);

        await Send(simulator, cyclops, new CyclopsMetadata(false, false, false, false, 1, 0f, true));

        Assert.IsFalse(entityRegistry.TryGetEntityById(seamoth.Id, out Entity _), "The saved world must not bring it back docked in the wreck.");
        Assert.IsTrue(entityRegistry.TryGetEntityById(dock.Id, out Entity _));
        foreach (Player player in new[] { simulator, otherPlayer, thirdPlayer })
        {
            Assert.AreEqual(seamoth.Id, ConnectedPlayers.SentTo<EntityDestroyed>(packetSender, player).Single().Id);
        }
    }

    [TestMethod]
    public async Task APlayerWhoLeftAboardIsNotLostWithTheDestroyedCyclops()
    {
        VehicleEntity cyclops = AddCyclops(new CyclopsMetadata(false, false, false, true, 1, 100f, false), simulator);
        PlayerEntity absentPlayer = new(new NitroxTransform(), 0, null, false, new NitroxId(), NitroxTechType.None, null, cyclops.Id, []);
        entityRegistry.AddEntity(absentPlayer);
        entityRegistry.ReparentEntity(absentPlayer, cyclops);

        await Send(simulator, cyclops, new CyclopsMetadata(false, false, false, false, 1, 0f, true));

        Assert.IsNull(absentPlayer.ParentId, "The wreck is not saved, and its children are not either.");
        Assert.IsTrue(entityRegistry.TryGetEntityById(absentPlayer.Id, out Entity _));
    }

    private VehicleEntity AddCyclops(CyclopsMetadata metadata, Player simulatedBy)
    {
        VehicleEntity cyclops = new(null, 0f, new NitroxTransform(), "", false, new NitroxId(), new NitroxTechType("Cyclops"), metadata);
        entityRegistry.AddOrUpdate(cyclops);
        Assert.IsTrue(simulationOwnershipData.TryAcquire(cyclops.Id, simulatedBy, SimulationLockType.EXCLUSIVE));
        return cyclops;
    }

    private Task Send(Player sender, Entity entity, EntityMetadata metadata)
    {
        return processor.Process(new AuthProcessorContext(sender, packetSender), new EntityMetadataUpdate(entity.Id, metadata));
    }

    private ModuleEntity AddSource(EntityMetadata metadata, Player simulatedBy)
    {
        ModuleEntity source = ModuleEntity.MakeEmpty();
        source.Id = new NitroxId();
        source.Metadata = metadata;
        entityRegistry.AddEntity(source);
        Assert.IsTrue(simulationOwnershipData.TryAcquire(source.Id, simulatedBy, SimulationLockType.TRANSIENT));
        return source;
    }
    [TestMethod]
    public async Task EquipmentThePlayerChangesInARunningGameIsStoredAsTheirsAndShownToTheOthers()
    {
        PlayerEntity body = AddBody(simulator, null);
        NitroxId tank = new();

        await Send(simulator, body, Worn(tank));

        simulator.EquippedItems.Should().ContainKey("Tank").WhoseValue.Should().Be(tank);
        ((PlayerMetadata)body.Metadata).EquippedItems.Single().Id.Should().Be(tank);
        ((PlayerMetadata)ConnectedPlayers.SentTo<EntityMetadataUpdate>(packetSender, otherPlayer).Single().NewValue).EquippedItems.Single().Id.Should().Be(tank);
    }

    [TestMethod]
    public async Task EquipmentOfAnotherPlayersBodyIsNotStored()
    {
        PlayerEntity body = AddBody(simulator, null);

        await Send(otherPlayer, body, Worn(new NitroxId()));

        simulator.EquippedItems.Should().BeEmpty();
        body.Metadata.Should().BeNull();
    }

    private static PlayerMetadata Worn(NitroxId tank) => new([new PlayerMetadata.EquippedItem(tank, "Tank", new NitroxTechType("Tank"))]);

    private PlayerEntity AddBody(Player owner, PlayerMetadata? metadata)
    {
        PlayerEntity body = new(new NitroxTransform(), 0, null, false, owner.GameObjectId, NitroxTechType.None, metadata, null, []);
        entityRegistry.AddOrUpdate(body);
        return body;
    }
}

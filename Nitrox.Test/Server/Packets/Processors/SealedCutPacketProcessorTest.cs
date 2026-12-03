using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Processors;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Test.Server.Packets.Processors;

[TestClass]
public sealed class SealedCutPacketProcessorTest
{
    private const float MAX = 450f;

    private ItemClaimScenario scenario;
    private SealedCutPacketProcessor processor;
    private WorldEntity door;

    [TestInitialize]
    public void Init()
    {
        scenario = new ItemClaimScenario();
        processor = new SealedCutPacketProcessor(scenario.EntityRegistry, NullLogger<SealedCutPacketProcessor>.Instance);
        door = new WorldEntity(new NitroxVector3(1, -2, 3), NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType("None"), 0, "door", false, new NitroxId(), null);
        scenario.EntityRegistry.AddOrUpdate(door);
    }

    [TestMethod]
    public async Task TwoPlayersCuttingAddUpAndEachCutIsPassedOn()
    {
        await processor.Process(scenario.Context(scenario.PlayerA), new SealedCut(door.Id, 25f, MAX, new StarshipDoorMetadata(true, false, true, 25f), false));
        await processor.Process(scenario.Context(scenario.PlayerB), new SealedCut(door.Id, 25f, MAX, new StarshipDoorMetadata(true, false, true, 50f), false));

        door.Metadata.Should().BeEquivalentTo(new StarshipDoorMetadata(true, false, true, 50f));
        scenario.SentToOthersOf<SealedCut>(scenario.PlayerA).Should().ContainSingle().Which.Amount.Should().Be(25f);
        scenario.SentToOthersOf<SealedCut>(scenario.PlayerB).Should().ContainSingle().Which.State.Should().BeNull();
    }

    [TestMethod]
    public async Task TheCutThatCompletesTheTotalOpensItForEveryoneAtOnce()
    {
        door.Metadata = new StarshipDoorMetadata(true, false, true, 440f);

        await processor.Process(scenario.Context(scenario.PlayerB), new SealedCut(door.Id, 25f, MAX, null, false));

        door.Metadata.Should().BeEquivalentTo(new StarshipDoorMetadata(true, false, false, MAX));
        scenario.SentTo<SealedCut>(scenario.PlayerB).Should().ContainSingle().Which.Finish.Should().BeTrue();
        scenario.SentToOthersOf<EntityMetadataUpdate>(scenario.PlayerB).Should().ContainSingle().Which.NewValue.Should().BeEquivalentTo(door.Metadata);
        scenario.SentToOthersOf<SealedCut>(scenario.PlayerB).Should().BeEmpty();
    }

    [TestMethod]
    public async Task ACutArrivingAfterTheOpeningChangesNothing()
    {
        door.Metadata = new StarshipDoorMetadata(true, false, false, MAX);

        await processor.Process(scenario.Context(scenario.PlayerA), new SealedCut(door.Id, 25f, MAX, null, false));

        door.Metadata.Should().BeEquivalentTo(new StarshipDoorMetadata(true, false, false, MAX));
        scenario.SentTo<SealedCut>(scenario.PlayerA).Should().BeEmpty();
        scenario.SentToOthersOf<SealedCut>(scenario.PlayerA).Should().BeEmpty();
    }
}

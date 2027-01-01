using System.Threading.Tasks;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class OpenableStateChangedProcessorTest
{
    [TestMethod]
    public async Task ADoorsStateIsKeptForPlayersWhoJoinLaterButNeverReplacesOtherMetadata()
    {
        TwoPlayerScenario scenario = new();
        OpenableStateChangedProcessor processor = new(scenario.EntityRegistry);
        CyclopsLightingMetadata lighting = new(true, true);
        PathBasedChildEntity door = new("Doors/Door1", new NitroxId(), null, null, null, []);
        PathBasedChildEntity panel = new("LightingPanel", new NitroxId(), null, lighting, null, []);
        scenario.EntityRegistry.AddEntities([door, panel]);

        await processor.Process(scenario.Context(scenario.PlayerA), new OpenableStateChanged(door.Id, true, 1f));
        await processor.Process(scenario.Context(scenario.PlayerA), new OpenableStateChanged(panel.Id, true, 1f));
        Assert.IsTrue(((OpenableMetadata)door.Metadata).IsOpen);
        Assert.AreSame(lighting, panel.Metadata);

        await processor.Process(scenario.Context(scenario.PlayerA), new OpenableStateChanged(door.Id, false, 1f));
        Assert.IsFalse(((OpenableMetadata)door.Metadata).IsOpen);
    }
}

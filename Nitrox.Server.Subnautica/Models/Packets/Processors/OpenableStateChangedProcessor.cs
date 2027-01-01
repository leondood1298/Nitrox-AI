using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A Cyclops door's state is kept on its entity for players who join later.
/// </summary>
internal sealed class OpenableStateChangedProcessor(EntityRegistry entityRegistry) : IAuthPacketProcessor<OpenableStateChanged>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;

    public async Task Process(AuthProcessorContext context, OpenableStateChanged packet)
    {
        // A door's state never takes the place of other metadata
        if (entityRegistry.TryGetEntityById(packet.Id, out Entity? door) && door.Metadata is null or OpenableMetadata)
        {
            door.Metadata = new OpenableMetadata(packet.IsOpen);
        }
        await context.SendToOthersAsync(packet);
    }
}

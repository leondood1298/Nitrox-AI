using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Adds up what players cut into something sealed (see <see cref="SealedCutAuthority" />). When the total is reached,
///     the last cutter and the others get the open state at the same moment.
/// </summary>
internal sealed class SealedCutPacketProcessor(EntityRegistry entityRegistry, ILogger<SealedCutPacketProcessor> logger) : IAuthPacketProcessor<SealedCut>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<SealedCutPacketProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, SealedCut packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity? entity))
        {
            logger.ZLogWarningOnce($"Player {context.Sender.Name} cut into {packet.Id}, which the server does not know");
            return;
        }
        EntityMetadata? cut = SealedCutAuthority.AddCut(entity.Metadata, packet.State, packet.Amount, packet.MaxAmount, out bool opened);
        if (cut == null)
        {
            // Already open: the open state is on its way to the sender or was sent
            return;
        }
        entity.Metadata = cut;
        if (!opened)
        {
            await context.SendToOthersAsync(new SealedCut(packet.Id, packet.Amount, packet.MaxAmount, null, false));
            return;
        }
        logger.ZLogInformation($"{entity.TechType?.Name ?? "Sealed object"} {packet.Id} was cut open, last by {context.Sender.Name}");
        await context.SendToOthersAsync(new EntityMetadataUpdate(packet.Id, cut));
        await context.ReplyAsync(new SealedCut(packet.Id, 0f, packet.MaxAmount, null, true));
    }
}

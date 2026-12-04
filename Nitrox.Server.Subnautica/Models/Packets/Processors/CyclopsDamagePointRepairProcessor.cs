using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Adds up the welds of players on a breach of a Cyclops (see <see cref="CyclopsDamagePointRepairs" />) and passes each
///     one on to the others, whose clients add it to their own copy of the breach.
/// </summary>
internal sealed class CyclopsDamagePointRepairProcessor(EntityRegistry entityRegistry, ILogger<CyclopsDamagePointRepairProcessor> logger) : IAuthPacketProcessor<CyclopsDamagePointRepair>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<CyclopsDamagePointRepairProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, CyclopsDamagePointRepair packet)
    {
        // A weld that arrives after the breach was closed by another player is not an error
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity? entity))
        {
            return;
        }
        if (entity.Metadata is not CyclopsDamagePointMetadata stored)
        {
            logger.ZLogWarningOnce($"Player {context.Sender.Name} welded {packet.Id}, which is not a Cyclops damage point");
            return;
        }
        CyclopsDamagePointMetadata? repaired = CyclopsDamagePointRepairs.AddRepair(stored, packet.Amount, packet.MaxHealth);
        if (repaired == null)
        {
            return;
        }
        entity.Metadata = repaired;
        // What the weld added here, which is less than sent when another player's weld already filled the breach
        await context.SendToOthersAsync(new CyclopsDamagePointRepair(packet.Id, repaired.Health - stored.Health, packet.MaxHealth));
    }
}

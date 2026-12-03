using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Adds up the welds of players on a radiation leak (see <see cref="RadiationLeakRepairs" />) and passes each one on to
///     the others, whose games add it to their own copy of the leak.
/// </summary>
internal sealed class RadiationLeakRepairProcessor(EntityRegistry entityRegistry, TimeService timeService, ILogger<RadiationLeakRepairProcessor> logger) : IAuthPacketProcessor<RadiationLeakRepair>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly TimeService timeService = timeService;
    private readonly ILogger<RadiationLeakRepairProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, RadiationLeakRepair packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity? entity) || entity.Metadata is not RadiationMetadata stored)
        {
            logger.ZLogWarningOnce($"Player {context.Sender.Name} welded the radiation leak {packet.Id}, which the server does not know");
            return;
        }
        RadiationMetadata? repaired = RadiationLeakRepairs.AddRepair(stored, packet.Amount, packet.MaxHealth, timeService.ActiveTime.TotalSeconds);
        if (repaired == null)
        {
            return;
        }
        entity.Metadata = repaired;
        if (repaired.FixRealTime >= 0f)
        {
            logger.ZLogInformation($"Radiation leak {packet.Id} was sealed, last by {context.Sender.Name}");
        }
        // What the weld added here, which is less than sent when another player's weld already filled the leak
        await context.SendToOthersAsync(new RadiationLeakRepair(packet.Id, repaired.Health - stored.Health, packet.MaxHealth));
    }
}

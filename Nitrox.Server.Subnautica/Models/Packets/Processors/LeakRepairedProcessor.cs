using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

sealed class LeakRepairedProcessor(WorldEntityManager worldEntityManager, RepairedBaseLeaks repairedBaseLeaks, ILogger<LeakRepairedProcessor> logger) : IAuthPacketProcessor<LeakRepaired>
{
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly RepairedBaseLeaks repairedBaseLeaks = repairedBaseLeaks;
    private readonly ILogger<LeakRepairedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, LeakRepaired packet)
    {
        bool firstRepair = repairedBaseLeaks.Add(packet.LeakId);
        if (worldEntityManager.TryDestroyEntity(packet.LeakId, out _))
        {
            await context.SendToOthersAsync(packet);
        }
        else if (firstRepair)
        {
            logger.ZLogWarning($"Leak entity {packet.LeakId} not found in registry (base: {packet.BaseId}, cell: {packet.RelativeCell}). The repair will not be forwarded to other players.");
        }
    }
}

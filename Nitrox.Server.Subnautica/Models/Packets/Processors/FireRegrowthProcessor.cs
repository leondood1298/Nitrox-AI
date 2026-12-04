using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Keeps the health of a fire growing back (Fire.ManagedUpdate) for players who spawn it later. Not passed on: the
///     other clients grow their copy at the same rate.
/// </summary>
internal sealed class FireRegrowthProcessor(SimulationOwnershipData simulationOwnershipData, EntityRegistry entityRegistry, ILogger<FireRegrowthProcessor> logger)
    : IAuthPacketProcessor<FireRegrowth>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<FireRegrowthProcessor> logger = logger;

    public Task Process(AuthProcessorContext context, FireRegrowth packet)
    {
        if (!(packet.Health > 0f) || float.IsInfinity(packet.Health))
        {
            logger.ZLogWarningOnce($"{context.Sender.Name} reported fire {packet.Id} growing back to {packet.Health}");
            return Task.CompletedTask;
        }
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity? fire))
        {
            // Put out by another player while the report was on its way
            logger.ZLogDebug($"Fire {packet.Id} grew back after it was removed");
            return Task.CompletedTask;
        }

        // A Cyclops fire is grown by the game that simulates the Cyclops, which also decides when fires start
        // (SubFire_CreateFire_Patch); a late report of a previous simulating player is dropped
        NitroxId simulatedId = fire is CyclopsFireEntity && fire.ParentId != null ? fire.ParentId : fire.Id;
        Player? simulatingPlayer = simulationOwnershipData.GetPlayerForLock(simulatedId);
        if (simulatingPlayer == null || simulatingPlayer.SessionId != context.Sender.SessionId)
        {
            return Task.CompletedTask;
        }

        fire.Metadata = new FireMetadata(packet.Health);
        return Task.CompletedTask;
    }
}

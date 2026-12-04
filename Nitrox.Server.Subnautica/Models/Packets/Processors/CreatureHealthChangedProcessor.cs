using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.Packets.Processors.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Shares the health of a creature reported by its simulating player with the players who can see it, who are the possible next simulating players,
///     and keeps it in the creature's metadata for the players who spawn it later.
/// </summary>
internal sealed class CreatureHealthChangedProcessor(
    SimulationOwnershipData simulationOwnershipData,
    PlayerManager playerManager,
    EntityRegistry entityRegistry,
    ILogger<CreatureHealthChangedProcessor> logger)
    : TransmitIfCanSeePacketProcessor<CreatureHealthChanged>(playerManager, entityRegistry)
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<CreatureHealthChangedProcessor> logger = logger;

    public override async Task Process(AuthProcessorContext context, CreatureHealthChanged packet)
    {
        if (!IsReportFromSimulatingPlayer(packet, simulationOwnershipData.GetPlayerForLock(packet.CreatureId), context.Sender))
        {
            return;
        }

        // A dead creature is no longer registered
        if (entityRegistry.TryGetEntityById(packet.CreatureId, out Entity entity))
        {
            if (CreatureMetadataAuthority.WithReportedHealth(entity.Metadata, packet.Health, packet.TempDamage) is { } stored)
            {
                entity.Metadata = stored;
            }
            else
            {
                logger.ZLogWarningOnce($"Health of {entity.Id} not kept: it holds {entity.Metadata?.GetType().Name} instead of creature metadata");
            }
        }

        // Also drops reports on dead creatures
        await TransmitIfCanSeeEntitiesAsync(context, packet, [packet.CreatureId]);
    }

    /// <summary>
    ///     Only the simulating player's health is real: this drops late (throttled) reports of a previous simulating player.
    /// </summary>
    internal static bool IsReportFromSimulatingPlayer(CreatureHealthChanged packet, Player? simulatingPlayer, Player sender)
    {
        // Receivers write the value directly, deaths are replicated by RemoveCreatureCorpse and EntityDestroyed
        if (!(packet.Health > 0f) || float.IsInfinity(packet.Health) || !(packet.TempDamage >= 0f) || float.IsInfinity(packet.TempDamage))
        {
            return false;
        }

        // Compared by session: Player's == compares the PeerId
        return simulatingPlayer != null && simulatingPlayer.SessionId == sender.SessionId;
    }
}

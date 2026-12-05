using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Sends a hit to the target's simulating player, the only one changing its health; when nobody simulates it, back to the sender.
/// </summary>
internal sealed class DamageActionProcessor(SimulationOwnershipData simulationOwnershipData, EntityRegistry entityRegistry, ILogger<DamageActionProcessor> logger)
    : IAuthPacketProcessor<DamageAction>
{
    internal const float MAX_DAMAGE = 100000f;

    internal const float MAX_LOCAL_DISTANCE = 10000f;

    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<DamageActionProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, DamageAction packet)
    {
        if (!IsSane(packet))
        {
            logger.ZLogWarningOnce($"Ignoring a hit of {packet.OriginalDamage} on {packet.TargetId} from {context.Sender.Name}: its values are out of range");
            return;
        }
        if (entityRegistry.TryGetEntityById(packet.TargetId, out Entity? target) && !TakesHits(target))
        {
            logger.ZLogWarningOnce($"Ignoring a hit on {packet.TargetId} from {context.Sender.Name}: a {target.GetType().Name} takes no forwarded hits");
            return;
        }

        Player? simulatingPlayer = simulationOwnershipData.GetPlayerForLock(packet.TargetId);
        if (simulatingPlayer == null)
        {
            // A re-routed hit comes from a player who doesn't have the target anymore, nobody is left to apply it
            if (packet.Hops > 0)
            {
                logger.ZLogDebug($"Dropping re-routed hit of {packet.OriginalDamage} on {packet.TargetId}: nobody simulates it");
                return;
            }

            // Nobody simulates it: the attacker decides
            logger.ZLogDebug($"Nobody simulates {packet.TargetId}, sending the hit of {packet.OriginalDamage} back to {context.Sender.Name}");
            await context.ReplyAsync(packet);
            return;
        }

        logger.ZLogTrace($"Sending hit of {packet.OriginalDamage} ({packet.Type}) on {packet.TargetId} from {context.Sender.Name} to simulating player {simulatingPlayer.Name}");
        await context.SendAsync(packet, simulatingPlayer.SessionId);
    }

    internal static bool IsSane(DamageAction packet)
    {
        // Negative damage would heal the target through LiveMixin.TakeDamage (NaN fails the comparison)
        return packet.OriginalDamage > 0f && packet.OriginalDamage <= MAX_DAMAGE && packet.Hops <= DamageAction.MAX_HOPS &&
               packet.LocalPosition.IsFinite() && Math.Abs(packet.LocalPosition.X) <= MAX_LOCAL_DISTANCE &&
               Math.Abs(packet.LocalPosition.Y) <= MAX_LOCAL_DISTANCE && Math.Abs(packet.LocalPosition.Z) <= MAX_LOCAL_DISTANCE;
    }

    internal static bool TakesHits(Entity target) => target is VehicleEntity || RemoveCreatureCorpseProcessor.MayBeCreature(target);
}

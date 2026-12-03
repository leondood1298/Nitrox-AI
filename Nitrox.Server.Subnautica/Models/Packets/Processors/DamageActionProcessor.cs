using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Sends a hit on a creature, a vehicle or a Cyclops to the target's simulating player, the only one changing its health.
///     When nobody simulates it, the hit goes back to the sender, who applies it on a creature like before and drops it on a
///     vehicle (whose health only a simulating player changes).
/// </summary>
internal sealed class DamageActionProcessor(SimulationOwnershipData simulationOwnershipData, ILogger<DamageActionProcessor> logger) : IAuthPacketProcessor<DamageAction>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly ILogger<DamageActionProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, DamageAction packet)
    {
        // Negative damage would heal the target through LiveMixin.TakeDamage (NaN fails the comparison)
        if (!(packet.OriginalDamage > 0f) || float.IsInfinity(packet.OriginalDamage) || packet.Hops > DamageAction.MAX_HOPS)
        {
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

            // Nobody simulates it (e.g. a creature the server doesn't simulate): the attacker decides like before
            logger.ZLogDebug($"Nobody simulates {packet.TargetId}, sending the hit of {packet.OriginalDamage} back to {context.Sender.Name}");
            await context.ReplyAsync(packet);
            return;
        }

        logger.ZLogTrace($"Sending hit of {packet.OriginalDamage} ({packet.Type}) on {packet.TargetId} from {context.Sender.Name} to simulating player {simulatingPlayer.Name}");
        // Also covers the sender being the simulating player without knowing it yet: its SimulationOwnershipChange went out earlier on the same ordered channel
        await context.SendAsync(packet, simulatingPlayer.SessionId);
    }
}

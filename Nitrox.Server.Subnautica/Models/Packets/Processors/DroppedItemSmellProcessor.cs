using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Whoever simulates a Stalker that picks the item up needs the dropping player's smell.
/// </summary>
internal sealed class DroppedItemSmellProcessor : IAuthPacketProcessor<DroppedItemSmell>
{
    // The smell Pickupable.Drop leaves
    private const float MAX_STRENGTH = 1f;

    public async Task Process(AuthProcessorContext context, DroppedItemSmell packet)
    {
        // A player only leaves their own smell, or they could make Stalkers befriend anybody
        if (packet.PlayerId == context.Sender.GameObjectId && packet.Strength is > 0f and <= MAX_STRENGTH && packet.Falloff > 0f && !float.IsInfinity(packet.Falloff))
        {
            await context.SendToOthersAsync(packet);
        }
    }
}

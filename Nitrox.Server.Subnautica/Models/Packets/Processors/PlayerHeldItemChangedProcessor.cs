using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class PlayerHeldItemChangedProcessor : IAuthPacketProcessor<PlayerHeldItemChanged>
{
    public async Task Process(AuthProcessorContext context, PlayerHeldItemChanged packet)
    {
        // The others would change whichever player the packet names
        if (packet.SessionId != context.Sender.SessionId)
        {
            return;
        }

        if (packet.IsFirstTime != null && !context.Sender.UsedItems.Contains(packet.IsFirstTime))
        {
            context.Sender.UsedItems.Add(packet.IsFirstTime);
        }
        // Without the first use: its animation is over when a joining player is told
        bool isDrawn = packet.Type is PlayerHeldItemChanged.ChangeType.DRAW_AS_TOOL or PlayerHeldItemChanged.ChangeType.DRAW_AS_ITEM;
        context.Sender.HeldItem = isDrawn ? new PlayerHeldItemChanged(packet.SessionId, packet.ItemId, packet.Type, null) : null;

        await context.SendToOthersAsync(packet);
    }
}

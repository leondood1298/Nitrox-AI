using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class BedEnterAnimationProcessor : IAuthPacketProcessor<BedEnterAnimation>
{
    public async Task Process(AuthProcessorContext context, BedEnterAnimation packet)
    {
        // The session comes from the connection, not from what the packet claims.
        context.Sender.Bed = new BedEnterAnimation(context.Sender.SessionId, packet.BedId, packet.AnimationKey);
        await context.SendToOthersAsync(context.Sender.Bed);
    }
}

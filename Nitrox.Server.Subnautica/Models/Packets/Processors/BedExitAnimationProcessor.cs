using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class BedExitAnimationProcessor : IAuthPacketProcessor<BedExitAnimation>
{
    public async Task Process(AuthProcessorContext context, BedExitAnimation packet)
    {
        context.Sender.Bed = null;
        await context.SendToOthersAsync(new BedExitAnimation(context.Sender.SessionId, packet.BedId, packet.AnimationKey));
    }
}

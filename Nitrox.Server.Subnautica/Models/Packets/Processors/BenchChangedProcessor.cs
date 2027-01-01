using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class BenchChangedProcessor : IAuthPacketProcessor<BenchChanged>
{
    public async Task Process(AuthProcessorContext context, BenchChanged packet)
    {
        // The others would seat whichever player the packet names
        if (packet.SessionId != context.Sender.SessionId)
        {
            return;
        }

        context.Sender.Bench = packet.ChangeState == BenchChanged.BenchChangeState.SITTING_DOWN ? packet : null;
        await context.SendToOthersAsync(packet);
    }
}

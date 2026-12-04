using System.Threading.Tasks;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class WelderUseProcessor(PlayerManager playerManager) : IClientPacketProcessor<WelderUse>
{
    private readonly PlayerManager playerManager = playerManager;

    public Task Process(ClientProcessorContext context, WelderUse packet)
    {
        return Task.CompletedTask;
    }
}

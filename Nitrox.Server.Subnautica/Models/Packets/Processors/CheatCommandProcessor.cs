using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

// Only logs: the client enforces who may use the console (ConsoleCommandPolicy)
internal sealed class CheatCommandProcessor(ILogger<CheatCommandProcessor> logger) : IAuthPacketProcessor<CheatCommand>
{
    private const Perms CONSOLE_PERMS = Perms.ADMIN;

    public async Task Process(AuthProcessorContext context, CheatCommand packet)
    {
        if (context.Sender.Permissions < CONSOLE_PERMS)
        {
            logger.ZLogWarning($"{context.Sender.Name} used cheat command: '{packet.Command}' without sufficient permissions.");
            return;
        }

        logger.ZLogInformation($"{context.Sender.Name} used cheat command: '{packet.Command}'");
    }
}

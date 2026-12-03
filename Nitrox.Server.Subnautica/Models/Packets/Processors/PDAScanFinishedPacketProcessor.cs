using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class PDAScanFinishedPacketProcessor(PdaManager pdaManager, WorldEntityManager worldEntityManager, ScannerRoomManager scannerRoomManager) : IAuthPacketProcessor<PDAScanFinished>
{
    private readonly PdaManager pdaManager = pdaManager;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;

    public async Task Process(AuthProcessorContext context, PDAScanFinished packet)
    {
        if (packet.WasAlreadyResearched)
        {
            await context.SendToOthersAsync(packet);
        }
        else if (pdaManager.TryAddScannedFragment(packet.Id, packet.Destroy, packet.TechType, packet.TotalFragments, out int unlocked, out bool fullyResearched))
        {
            // The scanning player gets the count too: its game counted only its own scan
            await context.SendToAllAsync(new PDAScanFinished(packet.Id, packet.TechType, unlocked, packet.TotalFragments, fullyResearched, packet.Destroy));
        }
        else
        {
            // Another player finished the scan of this fragment first: as in the game, one fragment counts once. The
            // sender's game counted its own scan as well, and gets the count as it is.
            await context.ReplyAsync(new PDAScanFinished(packet.Id, packet.TechType, unlocked, packet.TotalFragments, fullyResearched, packet.Destroy));
            return;
        }

        if (packet.Id != null && packet.Destroy)
        {
            await scannerRoomManager.EntityRemovedAsync(context.Sender, packet.Id);
            worldEntityManager.TryDestroyEntity(packet.Id, out _);
        }
    }
}

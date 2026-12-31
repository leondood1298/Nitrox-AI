using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class BatterySlotChangedProcessor(EntityRegistry entityRegistry, ItemClaims itemClaims, ILogger<BatterySlotChangedProcessor> logger) : IAuthPacketProcessor<BatterySlotChanged>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ItemClaims itemClaims = itemClaims;
    private readonly ILogger<BatterySlotChangedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, BatterySlotChanged packet)
    {
        if (!entityRegistry.TryGetEntityById<Entity>(packet.OwnerId, out _))
        {
            logger.ZLogError($"Couldn't find owner entity {packet.OwnerId} for battery slot '{packet.StorageRootPath}'");
            return;
        }

        bool isRemovalWon = await IsRemovalWonAsync(context, packet);
        // Clear/reparent the removed battery before installing the new one.
        if (isRemovalWon)
        {
            if (packet.RemovedBattery != null)
            {
                entityRegistry.AddOrUpdate(packet.RemovedBattery);
            }
            else if (packet.RemovedBatteryId != null)
            {
                entityRegistry.RemoveEntity(packet.RemovedBatteryId);
            }
        }

        bool isInstallWon = await IsInstallWonAsync(context, packet);
        if (isInstallWon && packet.InstalledBattery != null)
        {
            entityRegistry.AddOrUpdate(packet.InstalledBattery);
        }

        if (!isRemovalWon || !isInstallWon)
        {
            packet = new BatterySlotChanged(packet.OwnerId, packet.StorageRootPath, isRemovalWon ? packet.RemovedBatteryId : null, isRemovalWon ? packet.RemovedBattery : null, isInstallWon ? packet.InstalledBattery : null);
            if (packet.RemovedBatteryId == null && packet.RemovedBattery == null && packet.InstalledBattery == null)
            {
                return;
            }
        }
        await context.SendToOthersAsync(packet);
    }

    // Two players who took the same battery out at the same moment: the first keeps it
    private async Task<bool> IsRemovalWonAsync(AuthProcessorContext context, BatterySlotChanged packet)
    {
        if (packet.RemovedBatteryId != null && entityRegistry.TryGetEntityById(packet.RemovedBatteryId, out Entity? current) &&
            itemClaims.TryGetOtherHolder(current, context.Sender, out string? holderName))
        {
            await ItemClaimCorrections.PutBackAsync(context, current, holderName);
            return false;
        }
        return true;
    }

    // Two players who filled the same slot at the same moment: the first battery stays in
    private async Task<bool> IsInstallWonAsync(AuthProcessorContext context, BatterySlotChanged packet)
    {
        if (packet.InstalledBattery == null)
        {
            return true;
        }
        entityRegistry.TryGetEntityById(packet.InstalledBattery.Id, out Entity? current);
        if ((current == null || !itemClaims.TryGetOtherHolder(current, context.Sender, out string? winnerName)) && itemClaims.TryTakeBatterySlot(packet.InstalledBattery, out winnerName))
        {
            return true;
        }
        if (current != null)
        {
            await ItemClaimCorrections.PutBackAsync(context, current, winnerName!);
        }
        else
        {
            await ItemClaimCorrections.RemoveMadeItemAsync(context, packet.InstalledBattery, winnerName!, false);
        }
        return false;
    }
}

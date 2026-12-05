using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PDAScanFinishedProcessor : IClientPacketProcessor<PDAScanFinished>
{
    public Task Process(ClientProcessorContext context, PDAScanFinished packet)
    {
        if (packet.Id != null)
        {
            StoryManager.ScanCompleted(packet.Id, packet.Destroy);
        }
        if (packet.WasAlreadyResearched)
        {
            return Task.CompletedTask;
        }
        TechType packetTechType = packet.TechType.ToUnity();
        if (packet.FullyResearched)
        {
            bool wasComplete = PDAScanner.complete.Contains(packetTechType);
            PDAScanner.partial.RemoveAllFast(packetTechType, static (item, techType) => item.techType == techType);
            PDAScanner.complete.Add(packetTechType);
            // When two players scan the last fragments at the same time, no game counts up to the total itself, so no game
            // unlocked the blueprint. The scanning game unlocked it already when it did count up to the total.
            if (!wasComplete)
            {
                PDAScanner.EntryData entryData = PDAScanner.GetEntryData(packetTechType);
                if (entryData != null)
                {
                    PDAScanner.Unlock(entryData, true, true, true);
                }
            }
            return Task.CompletedTask;
        }
        if (PDAScanner.GetPartialEntryByKey(packetTechType, out PDAScanner.Entry entry))
        {
            entry.unlocked = packet.UnlockedAmount;
        }
        else
        {
            PDAScanner.Add(packetTechType, packet.UnlockedAmount);
        }
        return Task.CompletedTask;
    }
}

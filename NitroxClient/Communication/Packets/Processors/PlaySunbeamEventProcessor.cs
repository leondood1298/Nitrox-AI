using System;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using Story;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PlaySunbeamEventProcessor : IClientPacketProcessor<PlaySunbeamEvent>
{
    public Task Process(ClientProcessorContext context, PlaySunbeamEvent packet)
    {
        if (!StoryManager.IsStoryLoaded())
        {
            return Task.CompletedTask;
        }

        // TODO: Look into compound goals and OnUnlock goals to bring back the necessary ones
        int beginIndex = PlaySunbeamEvent.GetSunbeamGoalIndex(packet.EventKey);
        if (beginIndex == -1)
        {
            Log.Error($"Couldn't find the corresponding sunbeam event in {nameof(PlaySunbeamEvent.SunbeamGoals)} for key {packet.EventKey}");
            return Task.CompletedTask;
        }
        for (int i = beginIndex; i < PlaySunbeamEvent.SunbeamGoals.Length; i++)
        {
            string goalKey = PlaySunbeamEvent.SunbeamGoals[i];
            StoryGoalManager.main.completedGoals.Remove(goalKey);
            // Goals and radio messages of the previous run would otherwise play in the middle of the new one
            StoryGoalScheduler.main.schedule.RemoveAll(goal => string.Equals(goal.goalKey, goalKey, StringComparison.OrdinalIgnoreCase));
            StoryGoalManager.main.pendingRadioMessages.RemoveAll(key => string.Equals(key, goalKey, StringComparison.OrdinalIgnoreCase));
        }
        // Same execution as for StoryGoalCustomEventHandler commands
        StoryGoalManager.main.OnGoalComplete(packet.EventKey);
        return Task.CompletedTask;
    }
}

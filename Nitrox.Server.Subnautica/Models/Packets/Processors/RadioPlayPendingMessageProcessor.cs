using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class RadioPlayPendingMessageProcessor(StoryManager storyManager, ILogger<RadioPlayPendingMessageProcessor> logger) : IAuthPacketProcessor<RadioPlayPendingMessage>
{
    private readonly StoryManager storyManager = storyManager;
    private readonly ILogger<RadioPlayPendingMessageProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, RadioPlayPendingMessage packet)
    {
        // The packet names the message its click was for: of two clicks for one message, the first plays it for everyone
        // and the second plays nothing more, not the next message in the queue
        if (!storyManager.RemovePlayedRadioMessage(packet.MessageKey))
        {
            if (storyManager.ContainsCompletedStory(StoryManager.GetPlayedRadioMessageGoal(packet.MessageKey)))
            {
                logger.ZLogInformation($"The radio message {packet.MessageKey} was already played by another player's click");
                return;
            }
            logger.ZLogWarning($"A player played the radio message {packet.MessageKey} which is not in the radio queue");
            return;
        }
        await context.SendToOthersAsync(packet);
    }
}

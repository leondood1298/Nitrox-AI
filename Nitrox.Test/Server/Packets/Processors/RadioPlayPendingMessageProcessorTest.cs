using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Model.Networking;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     One click on the radio plays one message for everyone, whoever clicks.
/// </summary>
[TestClass]
public sealed class RadioPlayPendingMessageProcessorTest
{
    private readonly ConnectedPlayers players = new();
    private IPacketSender packetSender;
    private StoryManager storyManager;
    private RadioPlayPendingMessageProcessor processor;
    private Player first;
    private Player second;

    [TestInitialize]
    public void Init()
    {
        packetSender = Substitute.For<IPacketSender>();
        PdaManager pdaManager = new(NullLogger<PdaManager>.Instance);
        TimeService timeService = new(packetSender, new NtpSyncer(), NullLoggerFactory.Instance, NullLogger<TimeService>.Instance);
        storyManager = new StoryManager(packetSender, pdaManager, timeService, Options.Create(new SubnauticaServerOptions()), NullLogger<StoryManager>.Instance);
        processor = new RadioPlayPendingMessageProcessor(storyManager, NullLogger<RadioPlayPendingMessageProcessor>.Instance);
        first = players.Connect("First");
        second = players.Connect("Second");
    }

    [TestMethod]
    public async Task TwoClicksForTheSameMessage_PlayItOnceAndKeepTheNextMessageQueued()
    {
        storyManager.QueueRadioStory("RadioFirst");
        storyManager.QueueRadioStory("RadioSecond");

        await processor.Process(new AuthProcessorContext(first, packetSender), new RadioPlayPendingMessage("RadioFirst"));
        await processor.Process(new AuthProcessorContext(second, packetSender), new RadioPlayPendingMessage("RadioFirst"));

        storyManager.StoryGoalData.RadioQueue.Should().Equal("RadioSecond");
        await packetSender.Received(1).SendPacketToOthersAsync(Arg.Any<RadioPlayPendingMessage>(), first.SessionId);
        await packetSender.DidNotReceive().SendPacketToOthersAsync(Arg.Any<RadioPlayPendingMessage>(), second.SessionId);
    }
}

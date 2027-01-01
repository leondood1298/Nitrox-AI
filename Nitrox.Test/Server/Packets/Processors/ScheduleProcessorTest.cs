using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Model.Core;
using Nitrox.Model.Networking;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;
using NSubstitute;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class ScheduleProcessorTest
{
    private IPacketSender packetSender;
    private AuthProcessorContext context;
    private ScheduleProcessor processor;

    [TestInitialize]
    public void Init()
    {
        packetSender = Substitute.For<IPacketSender>();
        PdaManager pdaManager = new(NullLogger<PdaManager>.Instance);
        TimeService timeService = new(packetSender, new NtpSyncer(), NullLoggerFactory.Instance, NullLogger<TimeService>.Instance);
        StoryManager storyManager = new(packetSender, pdaManager, timeService, Options.Create(new SubnauticaServerOptions()), NullLogger<StoryManager>.Instance);
        processor = new ScheduleProcessor(new StoryScheduler(packetSender, pdaManager, storyManager, timeService, NullLogger<StoryScheduler>.Instance));

        context = new AuthProcessorContext(new ConnectedPlayers().Connect("Sender"), packetSender);
    }

    [TestMethod]
    public async Task RejectedGoalIsNotPassedOn()
    {
        // Already scheduled, then in the past: the server keeps neither, so the other players must not get them
        await processor.Process(context, new Schedule(10000f, "Goal_Later", 0));
        await processor.Process(context, new Schedule(10000f, "Goal_Later", 0));
        await processor.Process(context, new Schedule(1f, "Goal_Past", 0));

        await packetSender.Received(1).SendPacketToOthersAsync(Arg.Any<Schedule>(), Arg.Any<SessionId>());
    }
}

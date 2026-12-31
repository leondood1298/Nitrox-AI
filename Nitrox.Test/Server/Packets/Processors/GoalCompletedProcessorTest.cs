using System.Threading.Tasks;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using NSubstitute;
using Nitrox.Test.Server.Helper;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public sealed class GoalCompletedProcessorTest
{
    [TestMethod]
    public async Task RepeatedGoalKeepsTheFirstCompletionTimeWithoutThrowing()
    {
        Player player = new ConnectedPlayers().Connect("Scanner");
        AuthProcessorContext context = new(player, Substitute.For<IPacketSender>());
        GoalCompletedProcessor processor = new();

        await processor.Process(context, new GoalCompleted("Goal_Scanner", 10f));
        await processor.Process(context, new GoalCompleted("Goal_Scanner", 20f));

        player.PersonalCompletedGoalsWithTimestamp["Goal_Scanner"].Should().Be(10f);
    }
}

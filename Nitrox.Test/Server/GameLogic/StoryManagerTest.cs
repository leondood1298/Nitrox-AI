using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Model.Networking;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

[TestClass]
public sealed class StoryManagerTest
{
    private IPacketSender packetSender;
    private TimeService timeService;
    private PdaManager pdaManager;
    private StoryManager storyManager;

    [TestInitialize]
    public void Init()
    {
        packetSender = Substitute.For<IPacketSender>();
        pdaManager = new PdaManager(NullLogger<PdaManager>.Instance);
        timeService = new(packetSender, new NtpSyncer(), NullLoggerFactory.Instance, NullLogger<TimeService>.Instance);
        storyManager = new StoryManager(packetSender, pdaManager, timeService, Options.Create(new SubnauticaServerOptions()), NullLogger<StoryManager>.Instance);
    }

    [TestMethod]
    public void WithSharedInfection_AReturningPlayerWhoMissedAStage_ComesInAtTheWorldsStage()
    {
        storyManager.AddCompletedStory("Infection_Progress1");
        storyManager.AddCompletedStory("Infection_Progress3");
        PlayerStatsData stored = new(45f, 45f, 80f, 60f, 70f, 0.25f);

        PlayerStatsData sent = storyManager.WithSharedInfection(stored);

        sent.InfectionAmount.Should().Be(0.75f);
        sent.Health.Should().Be(80f);
        sent.Food.Should().Be(60f);
        sent.Water.Should().Be(70f);
        sent.Oxygen.Should().Be(45f);
    }

    [TestMethod]
    public void WithSharedInfection_APlayerWhoWasInfectedWhenTheWorldWasCured_ComesInCured()
    {
        storyManager.AddCompletedStory("Infection_Progress4");
        storyManager.AddCompletedStory("SelfScan4");
        storyManager.AddCompletedStory("Infection_Progress5");

        storyManager.WithSharedInfection(new PlayerStatsData(45f, 45f, 100f, 50f, 90f, 1f)).InfectionAmount.Should().Be(0f);
    }

    [TestMethod]
    public void WithSharedInfection_ANewWorld_GivesTheStartingInfectionOfTheServerOptions()
    {
        storyManager.WithSharedInfection(new PlayerStatsData(45f, 45f, 100f, 50f, 90f, 0f)).InfectionAmount.Should().Be(new SubnauticaServerOptions().DefaultInfectionValue);
    }

    [TestMethod]
    public void WithSharedInfection_AStoredAmountAboveTheStory_IsNotKept()
    {
        // A save from before the infection was shared: the player's own amount no longer counts
        storyManager.AddCompletedStory("Infection_Progress1");

        storyManager.WithSharedInfection(new PlayerStatsData(45f, 45f, 100f, 50f, 90f, 1f)).InfectionAmount.Should().Be(0.25f);
    }

    [TestMethod]
    public void RemovePlayedRadioMessage_RemovesThePlayedMessageEvenIfNotFirst()
    {
        storyManager.QueueRadioStory("RadioFirst");
        storyManager.QueueRadioStory("RadioSecond");

        storyManager.RemovePlayedRadioMessage("RadioSecond").Should().BeTrue();

        storyManager.StoryGoalData.RadioQueue.Should().Equal("RadioFirst");
        storyManager.ContainsCompletedStory("OnPlayRadioSecond").Should().BeTrue();
    }

    [TestMethod]
    public void RemovePlayedRadioMessage_MessageNotQueued_ChangesNothing()
    {
        storyManager.QueueRadioStory("RadioFirst");

        storyManager.RemovePlayedRadioMessage("RadioOther").Should().BeFalse();

        storyManager.StoryGoalData.RadioQueue.Should().Equal("RadioFirst");
        storyManager.ContainsCompletedStory("OnPlayRadioOther").Should().BeFalse();
    }

    [TestMethod]
    public void OnGoalCompleted_GunDisabled_RemovesTheLastSunbeamMessage()
    {
        storyManager.QueueRadioStory("RadioFirst");
        storyManager.QueueRadioStory(StoryManager.SUNBEAM_LAST_RADIO_MESSAGE);

        storyManager.OnGoalCompleted(StoryManager.GUN_DISABLED_GOAL);

        storyManager.StoryGoalData.RadioQueue.Should().Equal("RadioFirst");
        storyManager.ContainsCompletedStory($"OnPlay{StoryManager.SUNBEAM_LAST_RADIO_MESSAGE}").Should().BeFalse();
    }

    [TestMethod]
    public void OnGoalCompleted_OtherGoal_KeepsTheRadioQueue()
    {
        storyManager.QueueRadioStory(StoryManager.SUNBEAM_LAST_RADIO_MESSAGE);

        storyManager.OnGoalCompleted("Goal_Something");

        storyManager.StoryGoalData.RadioQueue.Should().Equal(StoryManager.SUNBEAM_LAST_RADIO_MESSAGE);
    }

    [TestMethod]
    public async Task TimeSkip_SendsTheMovedAuroraExplosionTimeWithTheNewTime()
    {
        storyManager.AuroraRealExplosionTime = timeService.ActiveTime + TimeSpan.FromSeconds(600);

        await timeService.SkipTimeAsync(TimeSpan.FromSeconds(100));

        AuroraAndTimeUpdate update = ConnectedPlayers.SentToAll<AuroraAndTimeUpdate>(packetSender).Should().ContainSingle().Subject;
        update.Restore.Should().BeFalse();
        update.TimeData.AuroraEventData.AuroraRealExplosionTime.Should().BeApproximately((float)(timeService.ActiveTime.TotalSeconds + 500), 0.1f);
        update.TimeData.TimePacket.CurrentTime.Should().BeApproximately(timeService.GameTime.TotalSeconds, 1);
        ConnectedPlayers.SentToAll<TimeChange>(packetSender).Should().BeEmpty();
    }

    [TestMethod]
    public async Task StartSunbeamEvent_DropsQueuedMessagesAndScheduledGoalsOfThePreviousRun()
    {
        StoryScheduler storyScheduler = new(packetSender, pdaManager, storyManager, timeService);
        storyManager.QueueRadioStory("RadioSunbeam2");
        storyScheduler.ScheduleStory(NitroxScheduledGoal.From(10000f, "PrecursorGunAimCheck", 0)).Should().BeTrue();

        await storyManager.StartSunbeamEvent(PlaySunbeamEvent.SunbeamEvent.STORYSTART.ToStoryKey(), storyScheduler);

        storyManager.StoryGoalData.RadioQueue.Should().BeEmpty();
        storyScheduler.ContainsScheduledStory("PrecursorGunAimCheck").Should().BeFalse();
    }

    [TestMethod]
    public async Task ClearAuroraFollowUps_TakesBackWhatTheRestoringPlayersGameReported()
    {
        StoryScheduler storyScheduler = new(packetSender, pdaManager, storyManager, timeService);
        storyManager.AddCompletedStory("RadioAfterExplosion");
        storyManager.AddCompletedStory("OnPlayRadioAfterExplosion");
        storyManager.QueueRadioStory("RadioLaterAfterExplosion");
        storyScheduler.ScheduleStory(NitroxScheduledGoal.From(10000f, "GoalScheduledAfterExplosion", 0)).Should().BeTrue();
        storyManager.ExpectAuroraFollowUps(1);

        bool cleared = await storyManager.ClearAuroraFollowUpsAsync(1, ["RadioAfterExplosion", "OnPlayRadioAfterExplosion", "RadioLaterAfterExplosion", "GoalScheduledAfterExplosion"], storyScheduler);

        cleared.Should().BeTrue();
        storyManager.ContainsCompletedStory("RadioAfterExplosion").Should().BeFalse();
        storyManager.ContainsCompletedStory("OnPlayRadioAfterExplosion").Should().BeFalse();
        storyManager.StoryGoalData.RadioQueue.Should().BeEmpty();
        storyScheduler.ContainsScheduledStory("GoalScheduledAfterExplosion").Should().BeFalse();
    }

    [TestMethod]
    public async Task ClearAuroraFollowUps_IgnoresReportsOfOtherPlayersAndRepeats()
    {
        StoryScheduler storyScheduler = new(packetSender, pdaManager, storyManager, timeService);
        storyManager.AddCompletedStory("Goal_Kept");
        storyManager.ExpectAuroraFollowUps(1);

        (await storyManager.ClearAuroraFollowUpsAsync(2, ["Goal_Kept"], storyScheduler)).Should().BeFalse("only the restoring player's game reports");
        (await storyManager.ClearAuroraFollowUpsAsync(1, [], storyScheduler)).Should().BeTrue();
        (await storyManager.ClearAuroraFollowUpsAsync(1, ["Goal_Kept"], storyScheduler)).Should().BeFalse("a restore is reported once");

        storyManager.ContainsCompletedStory("Goal_Kept").Should().BeTrue();
    }
}
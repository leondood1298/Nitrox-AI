using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.AppEvents.Core;
using Nitrox.Server.Subnautica.Models.GameLogic.Unlockables;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.GameLogic
{
    internal class StoryScheduler(IPacketSender packetSender, PdaManager pdaManager, StoryManager storyManager, TimeService timeService, ILogger<StoryScheduler> logger) : ISummarize
    {
        private readonly ILogger<StoryScheduler> logger = logger;
        private readonly IPacketSender packetSender = packetSender;
        private readonly PdaManager pdaManager = pdaManager;
        // Keyed as StoryGoalData.CompletedGoals: goal keys ignore case in the game
        private readonly ThreadSafeDictionary<string, NitroxScheduledGoal> scheduledStories = new(new Dictionary<string, NitroxScheduledGoal>(StoryGoalData.GoalKeyComparer), false);
        private readonly StoryManager storyManager = storyManager;
        private readonly TimeService timeService = timeService;

        private float ElapsedSecondsFloat => (float)timeService.GameTime.TotalSeconds;

        public async Task ScheduleStoriesIfNotInPast(IList<NitroxScheduledGoal> storyGoals)
        {
            for (int i = storyGoals.Count - 1; i >= 0; i--)
            {
                NitroxScheduledGoal newStoryGoal = storyGoals[i];

                // Ignore story and remove existing story from schedule if it should already be done.
                if (scheduledStories.TryGetValue(newStoryGoal.GoalKey, out NitroxScheduledGoal alreadyScheduledGoal))
                {
                    if (newStoryGoal.TimeExecute <= alreadyScheduledGoal.TimeExecute)
                    {
                        await UnscheduleStory(alreadyScheduledGoal.GoalKey);
                    }
                    continue;
                }

                scheduledStories.Add(newStoryGoal.GoalKey, newStoryGoal);
            }
        }

        public List<NitroxScheduledGoal> GetScheduledStories() => scheduledStories.Values.ToList();

        public bool ContainsScheduledStory(string storyGoalKey) => scheduledStories.ContainsKey(storyGoalKey);

        /// <summary>
        ///     A goal that is already scheduled moves to the new time if that is earlier: as in the game, the earliest
        ///     time of a goal counts.
        /// </summary>
        /// <returns>False if the goal was not scheduled (already scheduled for this time or earlier, already done or in the past).</returns>
        public bool ScheduleStory(NitroxScheduledGoal scheduledGoal)
        {
            if (scheduledStories.TryGetValue(scheduledGoal.GoalKey, out NitroxScheduledGoal alreadyScheduledGoal) && alreadyScheduledGoal.TimeExecute <= scheduledGoal.TimeExecute)
            {
                return false;
            }
            // If it's not already in any PDA stuff (completed goals or PDALog)
            if (IsTrackedStory(scheduledGoal.GoalKey) || scheduledGoal.TimeExecute <= ElapsedSecondsFloat)
            {
                return false;
            }
            scheduledStories[scheduledGoal.GoalKey] = scheduledGoal;
            return true;
        }

        /// <param name="storyGoalKey"></param>
        /// <param name="becauseOfTime">
        ///     When the server starts, it happens that there are still some goals that were supposed to happen
        ///     but didn't, so to make sure that they happen on at least one client, we postpone its execution
        /// </param>
        public async Task UnscheduleStory(string storyGoalKey, bool becauseOfTime = false)
        {
            if (!scheduledStories.TryGetValue(storyGoalKey, out NitroxScheduledGoal scheduledGoal))
            {
                return;
            }
            // The best solution, to ensure any bad simulation of client side, is to postpone the execution
            // If the goal is already done, no need to check anything
            if (becauseOfTime && !IsTrackedStory(storyGoalKey))
            {
                scheduledGoal.TimeExecute = ElapsedSecondsFloat + 15;
                await packetSender.SendPacketToAllAsync(new Schedule(scheduledGoal.TimeExecute, storyGoalKey, scheduledGoal.GoalType));
                return;
            }
            scheduledStories.Remove(storyGoalKey);
        }

        private bool IsTrackedStory(string storyGoalKey) => pdaManager.ContainsLog(storyGoalKey) || storyManager.ContainsCompletedStory(storyGoalKey);

        Task IEvent<ISummarize.Args>.OnEventAsync(ISummarize.Args args)
        {
            // The schedule as it is now: StoryGoalData.ScheduledGoals is the copy that was loaded and is refreshed only on save
            logger.ZLogInformation($"Scheduled goals: {scheduledStories.Count}");
            return Task.CompletedTask;
        }
    }
}

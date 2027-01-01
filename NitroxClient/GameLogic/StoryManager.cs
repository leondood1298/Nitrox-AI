using System;
using System.Collections.Generic;
using System.Linq;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using Story;
using UnityEngine;

namespace NitroxClient.GameLogic;

public static class StoryManager
{
    public static void ScanCompleted(NitroxId entityId, bool destroy)
    {
        string fragmentKey = entityId.ToString();
        PDAScanner.cachedProgress.Remove(fragmentKey);
        NitroxEntity.TryGetObjectFrom(entityId, out GameObject scanObject);
        if (destroy)
        {
            PDAScanner.fragments.Remove(fragmentKey);
            if (scanObject)
            {
                // Copy the SendMessage from PDAScanner.Scan() but we don't care about the EntryData
                scanObject.SendMessage("OnScanned", null, SendMessageOptions.DontRequireReceiver);
                GameObject.Destroy(scanObject);
            }
            return;
        }

        // The scanning client recorded the fragment already
        if (PDAScanner.fragments.ContainsKey(fragmentKey))
        {
            return;
        }
        // Recorded even when the object is not loaded here, else it could be scanned again once it is
        PDAScanner.fragments.Add(fragmentKey, 1f);
        if (scanObject)
        {
            scanObject.SendMessage("OnScanned", null, SendMessageOptions.DontRequireReceiver);
        }
    }

    // The game sets gunDisabled only in DisableGun and Awake; a goal completed through the network needs it too
    public static void OnCustomEventGoalCompleted(StoryGoalCustomEventHandler handler, string key)
    {
        if (string.Equals(key, handler.gunDeactivate.key, StringComparison.OrdinalIgnoreCase))
        {
            handler.gunDisabled = true;
        }
    }

    // Each client picks the Sunbeam shoot-down voice line from its own player's position
    public static bool IsSunbeamDestroyEventPickedByPosition(string key)
    {
        StoryGoalCustomEventHandler handler = StoryGoalCustomEventHandler.main;
        if (!handler)
        {
            return false;
        }
        return string.Equals(key, handler.sunbeamDestroyEventInRange.key, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(key, handler.sunbeamDestroyEventOutOfRange.key, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsGoalComplete(string key) => !string.IsNullOrEmpty(key) && StoryGoalManager.main && StoryGoalManager.main.IsGoalComplete(key);

    // The game completes some goals without StoryGoal.Execute (IntroLifepodDirector.OpenPDA and OnClosePDA,
    // PrecursorGlobalKeyActivator.ToggleDoor)
    public static void ReportGoalCompletedDirectly(IPacketSender packetSender, string key, bool wasComplete)
    {
        // Single player saves nothing after the launch either
        if (wasComplete || !Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || LaunchRocket.launchStarted || !IsGoalComplete(key))
        {
            return;
        }
        // The receivers complete it through StoryGoal.Execute
        packetSender.Send(new StoryGoalExecuted(key, StoryGoalExecuted.EventType.STORY));
    }

    // A session still loading can drop story packets: the snapshot it joins with is made later
    public static bool IsStoryLoaded() => StoryGoalManager.main && StoryGoalScheduler.main && DayNightCycle.main;

    public static void UpdateAuroraData(AuroraEventData auroraEventData)
    {
        // A time skip sends this to players still in the loading screen too; initial sync applies the Aurora data later
        if (!CrashedShipExploder.main)
        {
            return;
        }
        CrashedShipExploder.main.timeToStartCountdown = auroraEventData.TimeToStartCountdown;
        CrashedShipExploder.main.timeToStartWarning = auroraEventData.TimeToStartWarning;
    }

    // The server's time skips set the clock at once, unlike DayNightCycle.SkipTime: each Aurora step passed is acted on in order
    public static void ActOnAuroraEventsPassed(double timeBefore)
    {
        CrashedShipExploder exploder = CrashedShipExploder.main;
        DayNightCycle dayNightCycle = DayNightCycle.main;
        if (!exploder || !dayNightCycle || !Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            return;
        }

        double timeAfter = dayNightCycle.timePassedAsDouble;
        List<double> steps = AuroraTimeline.GetStepsPassed(timeBefore, timeAfter, exploder.timeToStartWarning, exploder.timeToStartCountdown);
        if (steps.Count == 0)
        {
            return;
        }

        AuroraWarnings auroraWarnings = Player.mainObject ? Player.mainObject.GetComponentInChildren<AuroraWarnings>(true) : null;
        foreach (double step in steps)
        {
            dayNightCycle.timePassedAsDouble = step;
            if (auroraWarnings)
            {
                auroraWarnings.Update();
            }
            exploder.Update();
        }
        dayNightCycle.timePassedAsDouble = timeAfter;
    }

    public static List<string> RestoreAurora()
    {
        List<string> followUps = CleanAuroraEvents();
        // Same logic as in OnConsoleCommand_restoreship but without the time recalculation
        CrashedShipExploder.main.SwapModels(false);
        CrashedShipExploder.main.fxControl.StopAndDestroy(0, 0f);
        CrashedShipExploder.main.fxControl.StopAndDestroy(1, 0f);
        return followUps;
    }

    /// <summary>
    ///     Takes back the Aurora's goals and the goals that followed from them (<see cref="AuroraFollowUps" />).
    /// </summary>
    public static List<string> CleanAuroraEvents()
    {
        StoryGoalManager storyGoalManager = StoryGoalManager.main;
        CompoundGoalTracker compoundGoalTracker = storyGoalManager.compoundGoalTracker;
        CompoundGoal[] compoundGoals = compoundGoalTracker && compoundGoalTracker.goalData ? compoundGoalTracker.goalData.goals : [];
        List<string> followUps = AuroraFollowUps.Find(AuroraEventData.GoalNames, compoundGoals.Select(goal => (goal.key, goal.preconditions)));
        HashSet<string> takenBack = new(AuroraEventData.GoalNames.Concat(followUps), StringComparer.OrdinalIgnoreCase);

        foreach (string eventKey in takenBack)
        {
            storyGoalManager.completedGoals.Remove(eventKey);
            PDALog.Remove(eventKey);
            StoryGoalScheduler.main.schedule.RemoveAll(goal => string.Equals(goal.goalKey, eventKey, StringComparison.OrdinalIgnoreCase));
        }
        storyGoalManager.pendingRadioMessages.RemoveAll(takenBack.Contains);

        // The tracker dropped the compound goals that triggered; they wait for the next explosion again
        if (compoundGoalTracker)
        {
            foreach (CompoundGoal goal in compoundGoals)
            {
                if (takenBack.Contains(goal.key) && goal.preconditions != null && goal.preconditions.Any(takenBack.Contains) &&
                    !compoundGoalTracker.goals.Exists(tracked => tracked.key == goal.key))
                {
                    compoundGoalTracker.goals.Add(goal);
                }
            }
        }
        return followUps;
    }
}

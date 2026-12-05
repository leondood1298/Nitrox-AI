using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.AppEvents.Core;
using Nitrox.Server.Subnautica.Models.GameLogic.Unlockables;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Manager for thread-safe access to <see cref="PdaStateData" />.
/// </summary>
internal sealed class PdaManager(ILogger<PdaManager> logger) : ISummarize
{
    private readonly ILogger<PdaManager> logger = logger;

    private readonly Lock pdaStateLock = new();

    // Not saved: a destroyed fragment can only be scanned again by a client that had not heard of the scan yet
    private readonly HashSet<NitroxId> scannedDestroyedFragments = [];

    /// <summary>
    ///     Any access to this state must use the same thread-safe lock to avoid one list being updated based on the invalid
    ///     state of another.
    /// </summary>
    public PdaStateData PdaState
    {
        private get;
        set
        {
            lock (pdaStateLock)
            {
                field = value;
            }
        }
    } = new();

    public PdaStateData GetPdaStateCopy()
    {
        lock (pdaStateLock)
        {
            return PdaState.GetFullCopy();
        }
    }

    public void AddKnownTechType(NitroxTechType techType, List<NitroxTechType> completedScannerEntries)
    {
        bool duplicateAttempt = false;
        try
        {
            lock (pdaStateLock)
            {
                PdaState.ScannerPartial.RemoveAllFast(completedScannerEntries, static (entry, list) => list.Contains(entry.TechType));
                foreach (NitroxTechType scannerEntry in completedScannerEntries)
                {
                    PdaState.ScannerComplete.Add(scannerEntry);
                }
                if (PdaState.KnownTechTypes.Contains(techType))
                {
                    duplicateAttempt = true;
                    return;
                }
                PdaState.KnownTechTypes.Add(techType);
            }
        }
        finally
        {
            if (duplicateAttempt)
            {
                logger.ZLogDebug($"There was an attempt of adding a duplicated entry in the {nameof(PdaState.KnownTechTypes)}: [{techType.Name}]");
            }
        }
    }

    public void AddAnalyzedTechType(NitroxTechType techType)
    {
        bool duplicateAttempt = false;
        try
        {
            lock (pdaStateLock)
            {
                if (PdaState.AnalyzedTechTypes.Contains(techType))
                {
                    duplicateAttempt = true;
                    return;
                }
                PdaState.AnalyzedTechTypes.Add(techType);
            }
        }
        finally
        {
            if (duplicateAttempt)
            {
                logger.ZLogDebug($"There was an attempt of adding a duplicated entry in the {nameof(PdaState.AnalyzedTechTypes)}: [{techType.Name}]");
            }
        }
    }

    public void AddEncyclopediaEntry(string entry)
    {
        bool duplicateAttempt = false;
        try
        {
            lock (pdaStateLock)
            {
                if (PdaState.EncyclopediaEntries.Contains(entry))
                {
                    duplicateAttempt = true;
                    return;
                }
                PdaState.EncyclopediaEntries.Add(entry);
            }
        }
        finally
        {
            if (duplicateAttempt)
            {
                logger.ZLogDebug($"There was an attempt of adding a duplicated entry in the {nameof(PdaState.EncyclopediaEntries)}: [{entry}]");
            }
        }
    }

    public void AddPDALogEntry(PDALogEntry entry)
    {
        bool duplicateAttempt = false;
        try
        {
            lock (pdaStateLock)
            {
                if (PdaState.PdaLog.Any(logEntry => string.Equals(logEntry.Key, entry.Key, StringComparison.OrdinalIgnoreCase)))
                {
                    duplicateAttempt = true;
                    return;
                }
                PdaState.PdaLog.Add(entry);
            }
        }
        finally
        {
            if (duplicateAttempt)
            {
                logger.ZLogDebug($"There was an attempt of adding a duplicated entry in the {nameof(PdaState.PdaLog)}: [{entry.Key}]");
            }
        }
    }

    /// <summary>
    ///     Counts a scan of one fragment once: when two players finish it at the same moment, the first to tell the server counts.
    /// </summary>
    /// <param name="fragmentId">Null for an object without an id (always counted).</param>
    public bool TryAddScannedFragment(NitroxId? fragmentId, bool destroyed, NitroxTechType techType, int totalFragments, out int unlocked, out bool fullyResearched)
    {
        lock (pdaStateLock)
        {
            if (fragmentId != null)
            {
                bool firstScan = destroyed ? scannedDestroyedFragments.Add(fragmentId) : PdaState.ScannerFragments.Add(fragmentId);
                if (!firstScan)
                {
                    unlocked = GetScannedFragmentCount(techType, Math.Max(1, totalFragments), out fullyResearched);
                    return false;
                }
            }
            unlocked = AddScannedFragment(techType, totalFragments, out fullyResearched);
            return true;
        }
    }

    private int GetScannedFragmentCount(NitroxTechType techType, int totalFragments, out bool fullyResearched)
    {
        fullyResearched = PdaState.ScannerComplete.Contains(techType);
        if (fullyResearched)
        {
            return totalFragments;
        }
        return PdaState.ScannerPartial.FirstOrDefault(e => e.TechType.Equals(techType))?.Unlocked ?? 0;
    }

    // Counted here and not by the clients so that two players finishing a scan of the same tech at once both count
    public int AddScannedFragment(NitroxTechType techType, int totalFragments, out bool fullyResearched)
    {
        totalFragments = Math.Max(1, totalFragments);
        lock (pdaStateLock)
        {
            if (PdaState.ScannerComplete.Contains(techType))
            {
                fullyResearched = true;
                return totalFragments;
            }

            PDAEntry entry = PdaState.ScannerPartial.FirstOrDefault(e => e.TechType.Equals(techType));
            int unlocked = Math.Min((entry?.Unlocked ?? 0) + 1, totalFragments);
            fullyResearched = unlocked >= totalFragments;
            if (fullyResearched)
            {
                PdaState.ScannerPartial.RemoveAllFast(techType, static (partialEntry, toRemove) => partialEntry.TechType.Equals(toRemove));
                PdaState.ScannerComplete.Add(techType);
            }
            else if (entry != null)
            {
                entry.Unlocked = unlocked;
            }
            else
            {
                PdaState.ScannerPartial.Add(new PDAEntry(techType, unlocked));
            }
            return unlocked;
        }
    }

    public InitialPDAData GetInitialPDAData()
    {
        lock (pdaStateLock)
        {
            return new(PdaState.KnownTechTypes.ToList(),
                       PdaState.AnalyzedTechTypes.ToList(),
                       PdaState.PdaLog.ToList(),
                       PdaState.EncyclopediaEntries.ToList(),
                       PdaState.ScannerFragments.ToList(),
                       PdaState.ScannerPartial.ToList(),
                       PdaState.ScannerComplete.ToList());
        }
    }

    public void RemovePdaLogsByKey(string eventKey)
    {
        lock (pdaStateLock)
        {
            PdaState.PdaLog.RemoveAllFast(eventKey, static (entry, keyToRemove) => string.Equals(entry.Key, keyToRemove, StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool ContainsCompletelyScannedTech(NitroxTechType techType)
    {
        lock (pdaStateLock)
        {
            return PdaState.ScannerComplete.Contains(techType);
        }
    }

    public bool ContainsLog(string pdaEntryId)
    {
        lock (pdaStateLock)
        {
            return PdaState.PdaLog.Any(entry => string.Equals(entry.Key, pdaEntryId, StringComparison.OrdinalIgnoreCase));
        }
    }

    Task IEvent<ISummarize.Args>.OnEventAsync(ISummarize.Args args)
    {
        int knownTechCount;
        int encyclopediaEntriesCount;
        lock (pdaStateLock)
        {
            knownTechCount = PdaState.KnownTechTypes.Count;
            encyclopediaEntriesCount = PdaState.EncyclopediaEntries.Count;
        }
        logger.ZLogInformation($"Known tech: {knownTechCount}");
        logger.ZLogInformation($"Encyclopedia entries: {encyclopediaEntriesCount}");

        return Task.CompletedTask;
    }
}

using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Bounded diagnostics for Scanner Room transitions; callers record transition boundaries only, never per-frame updates.
///     Line shape: <c>[SRD1] n= ep= side=S sid= ev= out= room= cam= slot= cams= roomLock= camLock= fp= reason=</c>.
///     <c>roomLock</c>/<c>camLock</c> name who simulates the room and camera (<c>3x</c>: session 3 exclusively, <c>1t</c>:
///     transiently, <c>none</c>). A gap in <c>n</c> is a repeated rejection that got no line; the next one carries <c>rep=</c>.
/// </summary>
internal sealed class ScannerRoomDiagnostics(ILogger<ScannerRoomDiagnostics> logger, SimulationOwnershipData? simulationOwnershipData = null,
    TimeProvider? timeProvider = null)
{
    public const string PREFIX = DiagnosticLineFormat.SCANNER_ROOM_TAG;

    public const int HISTORY_CAPACITY = 256;

    internal const int REASON_LENGTH = 64;

    private const int EVENT_NAME_LENGTH = 32;

    internal const string NO_LOCK = "none";

    // When this instance was not given the lock table
    internal const string UNKNOWN_LOCK = "?";

    // A client can make up ids and reasons, so thinning out repeats alone does not bound the log
    internal const int REJECTION_LINES_PER_WINDOW = 128;

    private const int REJECTION_KEY_CAPACITY = 256;
    private const int STATE_REVISION_CAPACITY = 256;

    internal static readonly TimeSpan REJECTION_WINDOW = TimeSpan.FromSeconds(60);

    private readonly Queue<ScannerRoomDiagnosticEntry> history = new(HISTORY_CAPACITY);
    private readonly object sync = new();
    private readonly DiagnosticRepeatSampler rejectionSampler = new(REJECTION_KEY_CAPACITY);
    private readonly Dictionary<string, long> lastStateRevisions = new(StringComparer.Ordinal);
    private readonly string epoch = DiagnosticLineFormat.NewEpoch();
    private readonly TimeProvider timeProvider = timeProvider ?? TimeProvider.System;
    private bool epochAnnounced;
    private long nextSequence;
    private long accepted;
    private long rejected;
    private long invariantFailures;
    private long checkpoints;
    private long suppressedWarnings;
    private bool rejectionWindowOpen;
    private long rejectionWindowStart;
    private int rejectionLinesInWindow;
    private long rejectionsMutedInWindow;
    private long ownFailures;
    private long unchangedRepeats;

    internal string Epoch => epoch;

    // Requests not recorded because they changed nothing and are repeated as a matter of course
    internal long UnchangedRepeats => Interlocked.Read(ref unchangedRepeats);

    internal long OwnFailures => Interlocked.Read(ref ownFailures);

    /// <param name="stateRevision">
    ///     For requests a client repeats on a timer: when it is the revision already recorded for this event and room,
    ///     nothing is recorded, so the repeats do not push every real transition out of the history.
    /// </param>
    public ScannerRoomDiagnosticEntry RecordAccepted(string eventName, MapRoomEntity? room = null, NitroxId? cameraId = null,
        SessionId? sessionId = null, int? slot = null, string? reason = null, long? stateRevision = null) =>
        Record(ScannerRoomDiagnosticOutcome.ACCEPTED, eventName, room, cameraId, sessionId, slot, reason, stateRevision: stateRevision);

    public ScannerRoomDiagnosticEntry RecordRejected(string eventName, MapRoomEntity? room = null, NitroxId? cameraId = null,
        SessionId? sessionId = null, int? slot = null, string? reason = null) =>
        Record(ScannerRoomDiagnosticOutcome.REJECTED, eventName, room, cameraId, sessionId, slot, reason);

    /// <summary>
    ///     Only a dropped change of target gets a line: repeated progress from the simulating player is dropped all the time.
    /// </summary>
    public void RecordStaleScanRequest(MapRoomEntity room, SessionId sessionId, MapRoomMetadata requested)
    {
        try
        {
            MapRoomMetadata? current = room.Metadata as MapRoomMetadata;
            if (current != null && Equals(current.TypeToScan, requested.TypeToScan))
            {
                Interlocked.Increment(ref unchangedRepeats);
                return;
            }
            Record(ScannerRoomDiagnosticOutcome.REJECTED, "scan_target", room, sessionId: sessionId,
                reason: $"stale_request_gen_{requested.Generation}_room_gen_{current?.Generation ?? 0}");
        }
        catch (Exception exception)
        {
            ReportOwnFailure(exception, ScannerRoomDiagnosticOutcome.REJECTED, "scan_target", sessionId);
        }
    }

    public ScannerRoomDiagnosticEntry RecordInvariantFailure(string eventName, MapRoomEntity? room = null, NitroxId? cameraId = null,
        SessionId? sessionId = null, int? slot = null, string? reason = null) =>
        Record(ScannerRoomDiagnosticOutcome.INVARIANT_FAILURE, eventName, room, cameraId, sessionId, slot, reason);

    public ScannerRoomDiagnosticEntry RecordCheckpoint(string eventName, MapRoomEntity room, string? reason = null)
    {
        string? invariantFailure;
        try
        {
            invariantFailure = ScannerRoomStateFingerprint.Validate(room);
        }
        catch (Exception exception)
        {
            return ReportOwnFailure(exception, ScannerRoomDiagnosticOutcome.CHECKPOINT, eventName, null);
        }
        return invariantFailure == null
            ? Record(ScannerRoomDiagnosticOutcome.CHECKPOINT, eventName, room, reason: reason)
            : Record(ScannerRoomDiagnosticOutcome.INVARIANT_FAILURE, $"{eventName}_invalid", room, reason: invariantFailure);
    }

    public ScannerRoomDiagnosticEntry RecordCapturedCheckpoint(string eventName, MapRoomEntity room,
        ScannerRoomStateSnapshot snapshot, string? invariantFailure, string? reason = null) =>
        invariantFailure == null
            ? Record(ScannerRoomDiagnosticOutcome.CHECKPOINT, eventName, room, reason: reason, capturedSnapshot: snapshot)
            : Record(ScannerRoomDiagnosticOutcome.INVARIANT_FAILURE, $"{eventName}_invalid", room,
                reason: invariantFailure, capturedSnapshot: snapshot);

    /// <summary>
    ///     Not an event: it has no number and does not enter the history, so it also works without a Scanner Room.
    /// </summary>
    public void RecordMark(string label)
    {
        try
        {
            lock (sync)
            {
                AnnounceEpoch();
                Write(LogLevel.Information, FormatMarker("mark", null, label));
            }
        }
        catch (Exception)
        {
            Interlocked.Increment(ref ownFailures);
        }
    }

    public IReadOnlyList<ScannerRoomDiagnosticEntry> GetHistory()
    {
        lock (sync)
        {
            return history.ToArray();
        }
    }

    public ScannerRoomDiagnosticCounters GetCounters()
    {
        lock (sync)
        {
            return new ScannerRoomDiagnosticCounters(nextSequence, accepted, rejected, invariantFailures, checkpoints, suppressedWarnings);
        }
    }

    internal string DescribeLock(NitroxId? id)
    {
        if (id == null)
        {
            return DiagnosticLineFormat.NOT_APPLICABLE;
        }
        if (simulationOwnershipData == null)
        {
            return UNKNOWN_LOCK;
        }
        return simulationOwnershipData.TryGetLock(id, out SimulationOwnershipData.PlayerLock playerLock)
            ? FormatLock(playerLock.Player.SessionId, playerLock.LockType)
            : NO_LOCK;
    }

    internal static string FormatLock(SessionId holder, SimulationLockType lockType) =>
        $"{DiagnosticLineFormat.Session(holder)}{(lockType == SimulationLockType.EXCLUSIVE ? 'x' : 't')}";

    private ScannerRoomDiagnosticEntry Record(ScannerRoomDiagnosticOutcome outcome, string eventName, MapRoomEntity? room,
        NitroxId? cameraId = null, SessionId? sessionId = null, int? slot = null, string? reason = null,
        ScannerRoomStateSnapshot? capturedSnapshot = null, long? stateRevision = null)
    {
        try
        {
            if (stateRevision is { } revision && IsUnchangedState(eventName, room, revision))
            {
                Interlocked.Increment(ref unchangedRepeats);
                return new ScannerRoomDiagnosticEntry(0, epoch, DiagnosticLineFormat.Token(eventName, EVENT_NAME_LENGTH), outcome, sessionId,
                    DiagnosticLineFormat.ShortId(room?.Id, false), DiagnosticLineFormat.NOT_APPLICABLE, slot, null, null, "unchanged");
            }
            return RecordCore(outcome, eventName, room, cameraId, sessionId, slot, reason, capturedSnapshot);
        }
        catch (Exception exception)
        {
            return ReportOwnFailure(exception, outcome, eventName, sessionId);
        }
    }

    private bool IsUnchangedState(string eventName, MapRoomEntity? room, long stateRevision)
    {
        string key = $"{eventName}|{room?.Id}";
        lock (sync)
        {
            if (lastStateRevisions.TryGetValue(key, out long recorded) && recorded == stateRevision)
            {
                return true;
            }
            if (lastStateRevisions.Count >= STATE_REVISION_CAPACITY)
            {
                // Deconstructed rooms never leave on their own; forgetting everything costs one extra line per room
                lastStateRevisions.Clear();
            }
            lastStateRevisions[key] = stateRevision;
            return false;
        }
    }

    /// <summary>
    ///     A diagnostics call must never break the processor it observes, which still has to answer and release its locks.
    /// </summary>
    private ScannerRoomDiagnosticEntry ReportOwnFailure(Exception exception, ScannerRoomDiagnosticOutcome outcome, string eventName,
        SessionId? sessionId)
    {
        long failures = Interlocked.Increment(ref ownFailures);
        if (DiagnosticRepeatSampler.IsSampledOccurrence(failures))
        {
            try
            {
                logger.ZLogError(exception, $"{PREFIX} could not record {eventName} (failure {failures} of the diagnostics themselves)");
            }
            catch (Exception)
            {
                // The log sink is what failed
            }
        }
        return new ScannerRoomDiagnosticEntry(0, epoch, DiagnosticLineFormat.Token(eventName, EVENT_NAME_LENGTH), outcome, sessionId,
            DiagnosticLineFormat.NOT_APPLICABLE, DiagnosticLineFormat.NOT_APPLICABLE, null, null, null, "diagnostics_failed");
    }

    private ScannerRoomDiagnosticEntry RecordCore(ScannerRoomDiagnosticOutcome outcome, string eventName, MapRoomEntity? room,
        NitroxId? cameraId, SessionId? sessionId, int? slot, string? reason, ScannerRoomStateSnapshot? capturedSnapshot)
    {
        // The room is a copy, or the live room handed over from inside the manager's gate, so it does not change here
        string roomLock = DescribeLock(room?.Id);
        string cameraLock = DescribeLock(cameraId);
        ScannerRoomStateSnapshot? snapshot = capturedSnapshot;
        int? cameraCount = null;
        if (snapshot is { } captured)
        {
            cameraCount = captured.CameraCount;
        }
        else if (room != null)
        {
            cameraCount = ScannerRoomStateFingerprint.GetCameras(room).Length;
            if (outcome is ScannerRoomDiagnosticOutcome.CHECKPOINT or ScannerRoomDiagnosticOutcome.INVARIANT_FAILURE)
            {
                snapshot = ScannerRoomStateFingerprint.Create(room);
            }
        }
        ScannerRoomDiagnosticEntry entry;
        lock (sync)
        {
            AnnounceEpoch();
            CloseRejectionWindowIfElapsed();
            entry = new ScannerRoomDiagnosticEntry(
                ++nextSequence,
                epoch,
                DiagnosticLineFormat.Token(eventName, EVENT_NAME_LENGTH),
                outcome,
                sessionId,
                DiagnosticLineFormat.ShortId(room?.Id, false),
                DiagnosticLineFormat.ShortId(cameraId, true),
                slot,
                snapshot?.CameraCount ?? cameraCount,
                snapshot?.Fingerprint,
                DiagnosticLineFormat.Token(reason, REASON_LENGTH),
                roomLock,
                cameraLock,
                Time: timeProvider.GetUtcNow());
            bool writeRejection = false;
            if (outcome == ScannerRoomDiagnosticOutcome.REJECTED)
            {
                writeRejection = ShouldWriteRejection(entry, out long occurrences);
                entry = entry with { Repeat = occurrences };
            }

            IncrementCounter(outcome);
            if (outcome == ScannerRoomDiagnosticOutcome.REJECTED && !writeRejection)
            {
                // Kept out of the history too: a request rejected on every packet would otherwise fill it within seconds
                suppressedWarnings++;
                return entry;
            }

            if (history.Count == HISTORY_CAPACITY)
            {
                history.Dequeue();
            }
            history.Enqueue(entry);
            Write(outcome is ScannerRoomDiagnosticOutcome.REJECTED or ScannerRoomDiagnosticOutcome.INVARIANT_FAILURE ? LogLevel.Warning : LogLevel.Information,
                entry.Format());
        }
        return entry;
    }

    private void Write(LogLevel level, string line)
    {
        try
        {
            if (level == LogLevel.Warning)
            {
                logger.ZLogWarning($"{line}");
            }
            else
            {
                logger.ZLogInformation($"{line}");
            }
        }
        catch (Exception)
        {
            Interlocked.Increment(ref ownFailures);
        }
    }

    // The UTC stamp lets this log be lined up with the client logs, which carry the same kind of marker
    private void AnnounceEpoch()
    {
        if (epochAnnounced)
        {
            return;
        }
        epochAnnounced = true;
        Write(LogLevel.Information, FormatMarker("epoch", null, "server_diagnostics_started"));
    }

    private string FormatMarker(string eventName, SessionId? sessionId, string reason) =>
        $"{DiagnosticLineFormat.Header(PREFIX, null, epoch, DiagnosticLineFormat.SERVER_SIDE, sessionId, eventName, "info")} utc={DiagnosticLineFormat.UtcStamp(timeProvider.GetUtcNow())} reason={DiagnosticLineFormat.Token(reason, REASON_LENGTH)}";

    /// <summary>
    ///     Repeats are thinned out, and one time window only gets a fixed number of lines. Per window, as a budget for the
    ///     whole run would be used up by the first busy minute.
    /// </summary>
    private bool ShouldWriteRejection(ScannerRoomDiagnosticEntry entry, out long occurrences)
    {
        string key = $"{entry.EventName}|{entry.SessionId}|{entry.RoomId}|{entry.CameraId}|{entry.Reason}";
        if (!rejectionSampler.Observe(key, out occurrences))
        {
            return false;
        }

        if (!rejectionWindowOpen)
        {
            rejectionWindowOpen = true;
            rejectionWindowStart = timeProvider.GetTimestamp();
            rejectionLinesInWindow = 0;
            rejectionsMutedInWindow = 0;
        }
        if (rejectionLinesInWindow < REJECTION_LINES_PER_WINDOW)
        {
            rejectionLinesInWindow++;
            return true;
        }
        if (rejectionsMutedInWindow == 0)
        {
            Write(LogLevel.Warning, FormatMarker("log_budget", null,
                $"rejections_muted_after_{REJECTION_LINES_PER_WINDOW}_lines_in_{(int)REJECTION_WINDOW.TotalSeconds}s"));
        }
        rejectionsMutedInWindow++;
        return false;
    }

    private void CloseRejectionWindowIfElapsed()
    {
        if (!rejectionWindowOpen || timeProvider.GetElapsedTime(rejectionWindowStart) < REJECTION_WINDOW)
        {
            return;
        }
        rejectionWindowOpen = false;
        if (rejectionsMutedInWindow > 0)
        {
            Write(LogLevel.Warning, FormatMarker("log_budget", null, $"rejections_logged_again_{rejectionsMutedInWindow}_were_muted"));
        }
    }

    private void IncrementCounter(ScannerRoomDiagnosticOutcome outcome)
    {
        switch (outcome)
        {
            case ScannerRoomDiagnosticOutcome.ACCEPTED:
                accepted++;
                break;
            case ScannerRoomDiagnosticOutcome.REJECTED:
                rejected++;
                break;
            case ScannerRoomDiagnosticOutcome.INVARIANT_FAILURE:
                invariantFailures++;
                break;
            case ScannerRoomDiagnosticOutcome.CHECKPOINT:
                checkpoints++;
                break;
        }
    }
}

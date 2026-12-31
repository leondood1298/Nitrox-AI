using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Helper;
using NitroxClient.Communication.Abstract;

namespace NitroxClient.GameLogic;

/// <summary>
///     Bounded log lines for base power source applies and relay voice transitions while a player joins.
///     Line shape: <c>[BPD1] n= ep= side=C sid= ev= out= base= source= power=current/max initial= wait= reason=</c>.
///     Reports the server refused (<c>out=reject</c>) are recorded for the whole session, thinned out when they repeat.
/// </summary>
public sealed class BasePowerClientDiagnostics
{
    // Enough to see every source and relay of a large base while a player joins
    private const int SOURCE_HISTORY_CAPACITY = 48;
    private const int AUDIO_HISTORY_CAPACITY = 16;

    private const int REPEAT_KEY_CAPACITY = 128;

    // Same as the server's BasePowerDiagnostics, so the two logs compare
    private const int REASON_LENGTH = 64;

    private readonly string epoch = DiagnosticLineFormat.NewEpoch();
    private readonly object sync = new();
    private readonly DiagnosticRepeatSampler repeatSampler = new(REPEAT_KEY_CAPACITY);
    private readonly IMultiplayerSession multiplayerSession;
    private bool epochAnnounced;
    private int audioEntries;
    private int sourceEntries;
    private long nextSequence;
    private bool audioTruncated;
    private bool sourceTruncated;

    public BasePowerClientDiagnostics(IMultiplayerSession multiplayerSession)
    {
        this.multiplayerSession = multiplayerSession;
    }

    public void RecordSourceApply(NitroxId? sourceId, PowerSourceMetadata metadata, bool objectFound,
        bool initialSyncCompleted, bool waitScreenWaiting, string reason)
    {
        BasePowerSourceTypes.TryGetCapacity(metadata.SourceType, out float maxPower);
        Record(false, "source_apply", objectFound ? "ok" : "missing", null, sourceId, metadata.Power, maxPower,
            initialSyncCompleted, waitScreenWaiting, $"{reason}_{metadata.SourceType}");
    }

    public void RecordAudioTransition(string eventName, bool suppressed, NitroxId? baseId, float power, float maxPower,
        bool initialSyncCompleted, bool waitScreenWaiting, string? reason)
    {
        Record(true, eventName, suppressed ? "suppress" : "pass", baseId, null, power, maxPower,
            initialSyncCompleted, waitScreenWaiting, reason ?? "live");
    }

    /// <summary>
    ///     A client reports once a second until it learns who simulates the source, so repeats are thinned out.
    /// </summary>
    public void RecordSourceRejected(NitroxId sourceId, PowerSourceMetadata canonical, string? reason) =>
        RecordProblem("source_update", "reject", sourceId, canonical, reason, WithoutDigits(reason));

    // Never throws: a failure here must not abort the power event or the metadata apply that reported it
    private void Record(bool audio, string eventName, string outcome, NitroxId? baseId, NitroxId? sourceId,
        float power, float maxPower, bool initialSyncCompleted, bool waitScreenWaiting, string reason)
    {
        try
        {
            RecordCore(audio, eventName, outcome, baseId, sourceId, power, maxPower, initialSyncCompleted, waitScreenWaiting, reason);
        }
        catch (Exception)
        {
            // A diagnostic must not break what it observes
        }
    }

    private void RecordCore(bool audio, string eventName, string outcome, NitroxId? baseId, NitroxId? sourceId,
        float power, float maxPower, bool initialSyncCompleted, bool waitScreenWaiting, string reason)
    {
        SessionId? sessionId = ReadLocalSessionId();
        string line;
        string? marker = null;
        lock (sync)
        {
            if (!epochAnnounced)
            {
                epochAnnounced = true;
                marker = $"{DiagnosticLineFormat.Header(DiagnosticLineFormat.BASE_POWER_TAG, null, epoch, DiagnosticLineFormat.CLIENT_SIDE, sessionId, "epoch", "info")} utc={DiagnosticLineFormat.UtcStamp(DateTimeOffset.UtcNow)} reason=client_diagnostics_started";
            }
            int capacity = audio ? AUDIO_HISTORY_CAPACITY : SOURCE_HISTORY_CAPACITY;
            bool atCapacity = audio ? audioEntries >= capacity : sourceEntries >= capacity;
            if (atCapacity)
            {
                bool alreadyTruncated = audio ? audioTruncated : sourceTruncated;
                if (alreadyTruncated)
                {
                    return;
                }
                if (audio)
                {
                    audioTruncated = true;
                }
                else
                {
                    sourceTruncated = true;
                }
                line = FormatLine(++nextSequence, sessionId, audio ? "audio_trace_limit" : "source_trace_limit",
                    "truncated", null, null, 0f, 0f, initialSyncCompleted, waitScreenWaiting, $"capacity_{capacity}");
            }
            else
            {
                if (audio)
                {
                    audioEntries++;
                }
                else
                {
                    sourceEntries++;
                }

                line = FormatLine(++nextSequence, sessionId, eventName, outcome, baseId, sourceId, power, maxPower,
                    initialSyncCompleted, waitScreenWaiting, reason);
            }
        }
        if (marker != null)
        {
            // Its UTC stamp lines this log up with the server's and the other clients'
            Write(marker);
        }
        Write(line);
    }

    private void RecordProblem(string eventName, string outcome, NitroxId sourceId, PowerSourceMetadata shown, string? reason, string repeatKey)
    {
        try
        {
            SessionId? sessionId = ReadLocalSessionId();
            BasePowerSourceTypes.TryGetCapacity(shown.SourceType, out float maxPower);
            string line;
            string? marker = null;
            lock (sync)
            {
                if (!repeatSampler.Observe($"{eventName}|{sourceId}|{repeatKey}", out long occurrences))
                {
                    return;
                }
                if (!epochAnnounced)
                {
                    epochAnnounced = true;
                    marker = $"{DiagnosticLineFormat.Header(DiagnosticLineFormat.BASE_POWER_TAG, null, epoch, DiagnosticLineFormat.CLIENT_SIDE, sessionId, "epoch", "info")} utc={DiagnosticLineFormat.UtcStamp(DateTimeOffset.UtcNow)} reason=client_diagnostics_started";
                }
                line = FormattableString.Invariant(
                    $"{DiagnosticLineFormat.Header(DiagnosticLineFormat.BASE_POWER_TAG, ++nextSequence, epoch, DiagnosticLineFormat.CLIENT_SIDE, sessionId, eventName, outcome)} base={DiagnosticLineFormat.NOT_APPLICABLE} source={DiagnosticLineFormat.ShortId(sourceId, true)} power={shown.Power:F2}/{maxPower:F2} initial={DiagnosticLineFormat.NOT_APPLICABLE} wait={DiagnosticLineFormat.NOT_APPLICABLE}{(occurrences > 1 ? $" rep={DiagnosticLineFormat.Number(occurrences)}" : "")} reason={DiagnosticLineFormat.Token($"{shown.SourceType}_{reason}", REASON_LENGTH)}");
            }
            if (marker != null)
            {
                Write(marker);
            }
            Write(line);
        }
        catch (Exception)
        {
            // A diagnostic must not break what it observes
        }
    }

    // Rejection reasons quote the offending value, so repeats are recognised without its numbers
    private static string WithoutDigits(string? reason)
    {
        if (string.IsNullOrEmpty(reason))
        {
            return "";
        }
        char[] kept = new char[reason.Length];
        int length = 0;
        foreach (char character in reason)
        {
            if (!char.IsDigit(character))
            {
                kept[length++] = character;
            }
        }
        return new string(kept, 0, length);
    }

    private SessionId? ReadLocalSessionId()
    {
        try
        {
            return multiplayerSession.Reservation?.SessionId;
        }
        catch (Exception)
        {
            // The session is torn down while late packets are still being applied
            return null;
        }
    }

    // A failing log sink must not undo the bookkeeping already done for the event
    private void Write(string line)
    {
        try
        {
            Log.Info(line);
        }
        catch (Exception)
        {
            // A diagnostic must not break what it observes
        }
    }

    private string FormatLine(long sequence, SessionId? sessionId, string eventName, string outcome, NitroxId? baseId, NitroxId? sourceId,
        float power, float maxPower, bool initialSyncCompleted, bool waitScreenWaiting, string reason) =>
        FormattableString.Invariant(
            $"{DiagnosticLineFormat.Header(DiagnosticLineFormat.BASE_POWER_TAG, sequence, epoch, DiagnosticLineFormat.CLIENT_SIDE, sessionId, eventName, outcome)} base={DiagnosticLineFormat.ShortId(baseId, true)} source={DiagnosticLineFormat.ShortId(sourceId, true)} power={power:F2}/{maxPower:F2} initial={(initialSyncCompleted ? 1 : 0)} wait={(waitScreenWaiting ? 1 : 0)} reason={DiagnosticLineFormat.Token(reason)}");
}

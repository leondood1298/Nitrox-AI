using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Finds two players' metadata changes of one entity that crossed on their way. The server keeps the last one, but the
///     client whose change came last applied the other's after its own, so it must be told what the server kept.
/// </summary>
internal sealed class MetadataWriteCrossings(TimeProvider? timeProvider = null)
{
    // Longer than a change takes to reach a client, also on a slow link
    public static readonly TimeSpan CROSSING_TIME = TimeSpan.FromSeconds(5);

    private readonly Dictionary<NitroxId, (SessionId Writer, DateTimeOffset At)> lastWrites = [];
    private readonly Lock lastWritesLock = new();
    private readonly TimeProvider timeProvider = timeProvider ?? TimeProvider.System;

    /// <returns>True if the change may have crossed another player's.</returns>
    public bool Kept(NitroxId entityId, SessionId writer)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (lastWritesLock)
        {
            bool crossed = lastWrites.TryGetValue(entityId, out (SessionId Writer, DateTimeOffset At) last) && Crossed(last.Writer, last.At, writer, now);
            lastWrites[entityId] = (writer, now);
            if (lastWrites.Count > 4096)
            {
                Forget(now);
            }
            return crossed;
        }
    }

    internal static bool Crossed(SessionId lastWriter, DateTimeOffset lastAt, SessionId writer, DateTimeOffset now)
    {
        return lastWriter != writer && now - lastAt < CROSSING_TIME;
    }

    private void Forget(DateTimeOffset now)
    {
        List<NitroxId> old = [];
        foreach (KeyValuePair<NitroxId, (SessionId Writer, DateTimeOffset At)> write in lastWrites)
        {
            if (now - write.Value.At >= CROSSING_TIME)
            {
                old.Add(write.Key);
            }
        }
        foreach (NitroxId id in old)
        {
            lastWrites.Remove(id);
        }
    }
}

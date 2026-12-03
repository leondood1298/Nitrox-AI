using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Finds two players' changes of one entity's metadata that crossed on their way (two players rename one beacon, write
///     one sign, open one door at the same moment). Each game shows its own change at once and the other's when it arrives;
///     the server keeps the one it got last. The player whose change the server got first ends with the other's, as does
///     the server, but the player whose change came last applied the other's after its own and would keep that one: it must
///     be told what the server kept.
/// </summary>
/// <remarks>
///     A change crossed another when the server relayed another player's change of that entity a moment before: that
///     change may reach the sender's game after the sender's own. Only for metadata that the server keeps as it was sent,
///     last one wins; metadata a manager decides has its own answer to the sender.
/// </remarks>
internal sealed class MetadataWriteCrossings(TimeProvider? timeProvider = null)
{
    /// <summary>
    ///     Longer than a change takes to go from the server to a game, also on a slow link. A change another player made
    ///     earlier than that has reached the sender's game before the sender made its own.
    /// </summary>
    public static readonly TimeSpan CROSSING_TIME = TimeSpan.FromSeconds(5);

    private readonly Dictionary<NitroxId, (SessionId Writer, DateTimeOffset At)> lastWrites = [];
    private readonly Lock lastWritesLock = new();
    private readonly TimeProvider timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>
    ///     Notes that the server kept a change of the entity's metadata sent by <paramref name="writer" />.
    /// </summary>
    /// <returns>True if the change may have crossed another player's: the sender must be sent what the server kept.</returns>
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

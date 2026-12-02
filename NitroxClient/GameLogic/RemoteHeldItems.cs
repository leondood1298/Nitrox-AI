using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     What each remote player last held, and which of their held-item updates is the newest. An update may wait some
///     frames for its item to spawn; a newer update of the same player arriving meanwhile makes it stale, as applying it
///     afterwards would undo the newer one.
/// </summary>
public sealed class RemoteHeldItems
{
    private readonly Dictionary<SessionId, long> newestUpdateBySession = [];
    private readonly Dictionary<SessionId, NitroxId> heldItemBySession = [];

    /// <summary>
    ///     Counts across all players so that an update still waiting for a player who left never matches an update of
    ///     someone given the same session id later.
    /// </summary>
    private long updateCount;

    /// <returns>The number of this update, to be checked with <see cref="IsNewest" /> before it is applied.</returns>
    public long Received(SessionId sessionId)
    {
        long update = ++updateCount;
        newestUpdateBySession[sessionId] = update;
        return update;
    }

    /// <summary>
    ///     False when a newer update of the same player arrived or the player left since this one was received.
    /// </summary>
    public bool IsNewest(SessionId sessionId, long update)
    {
        return newestUpdateBySession.TryGetValue(sessionId, out long newest) && newest == update;
    }

    /// <summary>
    ///     Records an applied update of the player.
    /// </summary>
    /// <returns>The item the update concerned before this one, of this player only.</returns>
    public Optional<NitroxId> Applied(SessionId sessionId, NitroxId itemId)
    {
        Optional<NitroxId> previous = Optional.Empty;
        if (heldItemBySession.TryGetValue(sessionId, out NitroxId previousId))
        {
            previous = Optional.Of(previousId);
        }
        heldItemBySession[sessionId] = itemId;
        return previous;
    }

    /// <summary>
    ///     The player left: their waiting updates become stale.
    /// </summary>
    /// <returns>The item their last applied update concerned.</returns>
    public Optional<NitroxId> Forget(SessionId sessionId)
    {
        newestUpdateBySession.Remove(sessionId);
        if (heldItemBySession.TryGetValue(sessionId, out NitroxId heldId))
        {
            heldItemBySession.Remove(sessionId);
            return Optional.Of(heldId);
        }
        return Optional.Empty;
    }
}

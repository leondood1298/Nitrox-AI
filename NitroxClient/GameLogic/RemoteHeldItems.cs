using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     An update may wait some frames for its item to spawn; a newer one of the same player makes it stale, as applying it would undo the newer one.
/// </summary>
public sealed class RemoteHeldItems
{
    private readonly Dictionary<SessionId, long> newestUpdateBySession = [];
    private readonly Dictionary<SessionId, NitroxId> heldItemBySession = [];

    // Across all players, so a waiting update of a player who left never matches a later player with the same session id.
    private long updateCount;

    public long Received(SessionId sessionId)
    {
        long update = ++updateCount;
        newestUpdateBySession[sessionId] = update;
        return update;
    }

    public bool IsNewest(SessionId sessionId, long update)
    {
        return newestUpdateBySession.TryGetValue(sessionId, out long newest) && newest == update;
    }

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

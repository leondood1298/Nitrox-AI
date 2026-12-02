using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A partition door of a large room opens for a player inside a base near it (BasePartitionDoor.GetState). The game
///     only measures its own player, so another player walked through a closed door: the other players inside a base are
///     measured the same way.
/// </summary>
public static class PartitionDoors
{
    /// <summary>
    ///     BasePartitionDoor.GetState's rule: within a metre in height, and within 1.5 m across to open, 2.5 m to stay open.
    /// </summary>
    /// <param name="dx">The player's position minus the door's, across.</param>
    /// <param name="dy">The player's position minus the door's, in height.</param>
    /// <param name="dz">The player's position minus the door's, across.</param>
    /// <param name="open">Whether the door is open now.</param>
    public static bool OpensFor(float dx, float dy, float dz, bool open)
    {
        if (Mathf.Abs(dy) >= 1f)
        {
            return false;
        }
        float distanceSquared = dx * dx + dz * dz;
        return distanceSquared < (open ? 6.25f : 2.25f);
    }

    /// <summary>
    ///     Whether another player inside a base keeps the door open.
    /// </summary>
    public static bool OpensForRemotePlayer(BasePartitionDoor door, PlayerManager playerManager)
    {
        Vector3 doorPosition = door.transform.position;
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            if (!remotePlayer.Body || !remotePlayer.SubRoot || !remotePlayer.SubRoot.isBase)
            {
                continue;
            }
            Vector3 offset = remotePlayer.Body.transform.position - doorPosition;
            if (OpensFor(offset.x, offset.y, offset.z, door.open))
            {
                return true;
            }
        }
        return false;
    }
}

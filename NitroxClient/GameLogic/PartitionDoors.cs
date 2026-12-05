using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     BasePartitionDoor.GetState only measures the local player, so remote players inside a base are measured the same way.
/// </summary>
public static class PartitionDoors
{
    // BasePartitionDoor.GetState's rule: within a metre in height, and 1.5 m across to open, 2.5 m to stay open.
    public static bool OpensFor(float dx, float dy, float dz, bool open)
    {
        if (Mathf.Abs(dy) >= 1f)
        {
            return false;
        }
        float distanceSquared = dx * dx + dz * dz;
        return distanceSquared < (open ? 6.25f : 2.25f);
    }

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

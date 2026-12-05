using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic;

// A player standing still sends no movement for a while, so a new body would wait at the world's origin
public static class RemoteBodyPlacement
{
    public static (Vector3 Position, Quaternion Rotation) Place(Vector3 localPosition, Quaternion localRotation, bool hasParent, Vector3 parentPosition, Quaternion parentRotation)
    {
        if (!hasParent)
        {
            return (localPosition, localRotation);
        }

        return (parentPosition + parentRotation * localPosition, parentRotation * localRotation);
    }
}

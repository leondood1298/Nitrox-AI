using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     Where a body that has just been made stands, from the player entity the server keeps. A player who stands still or
///     is in a cinematic sends no movement for a while, and the body would wait at the world's origin until then.
/// </summary>
public static class RemoteBodyPlacement
{
    /// <param name="localPosition">The entity's position, relative to its parent if it has one.</param>
    /// <param name="localRotation">The entity's rotation, relative to its parent if it has one.</param>
    /// <param name="hasParent">Whether the entity is inside a base, a Cyclops or a lifepod.</param>
    /// <param name="parentPosition">The parent's position in the world.</param>
    /// <param name="parentRotation">The parent's rotation in the world.</param>
    /// <returns>The world position and rotation.</returns>
    public static (Vector3 Position, Quaternion Rotation) Place(Vector3 localPosition, Quaternion localRotation, bool hasParent, Vector3 parentPosition, Quaternion parentRotation)
    {
        if (!hasParent)
        {
            return (localPosition, localRotation);
        }

        // The server keeps a world rotation from every movement packet, bases included, and its local one under the
        // parent follows from it.
        return (parentPosition + parentRotation * localPosition, parentRotation * localRotation);
    }
}

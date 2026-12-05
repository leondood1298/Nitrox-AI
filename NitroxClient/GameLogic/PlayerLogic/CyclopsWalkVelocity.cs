using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     How fast a remote player walks inside a Cyclops, in the Cyclops' frame, from the positions they send and our clock.
///     A player who stops sending is taken to stand still.
/// </summary>
public sealed class CyclopsWalkVelocity
{
    public const float MINIMUM_INTERVAL = 0.0001f;

    public const float EXPIRY_SECONDS = 0.25f;

    // A teleport or a missed stretch of packets is not shown as a sprint
    public const float MAXIMUM_SPEED = 10f;

    private bool hasReference;
    private Vector3 referencePosition;
    private float referenceTime;
    private Vector3 velocity;
    private float lastPacketTime;

    public void Reset()
    {
        hasReference = false;
        velocity = Vector3.zero;
    }

    public void OnPacket(Vector3 localPosition, float now)
    {
        lastPacketTime = now;
        if (!hasReference)
        {
            hasReference = true;
            referencePosition = localPosition;
            referenceTime = now;
            velocity = Vector3.zero;
            return;
        }

        float elapsed = now - referenceTime;
        if (elapsed < MINIMUM_INTERVAL)
        {
            // Packets that arrive in one frame: the last one is where the player is now
            referencePosition = localPosition;
            return;
        }

        velocity = Vector3.ClampMagnitude((localPosition - referencePosition) / elapsed, MAXIMUM_SPEED);
        referencePosition = localPosition;
        referenceTime = now;
    }

    public Vector3 GetVelocity(float now)
    {
        if (!hasReference || now - lastPacketTime > EXPIRY_SECONDS)
        {
            return Vector3.zero;
        }
        return velocity;
    }
}

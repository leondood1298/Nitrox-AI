using System;
using Nitrox.Model.DataStructures.Unity;

namespace NitroxClient.GameLogic;

/// <summary>
///     A moving or turning player is sent every frame, up to <see cref="MAX_SENDS_PER_SECOND" />; a still one sends one
///     packet with no speed, then only a resync every few seconds.
/// </summary>
public sealed class PlayerMovementThrottle
{
    public const float MINIMAL_MOVEMENT = 0.01f;

    public const float MINIMAL_ROTATION = 0.5f;

    public const float STANDING_STILL_SPEED = 0.05f;

    public const float RESYNC_PERIOD = 2f;

    public const int MAX_SENDS_PER_SECOND = 60;

    // Frame times wobble: at 60 frames a second a strict limit would skip every frame that came a little early.
    private const float SEND_TIME_TOLERANCE = 0.002f;

    private bool hasSent;
    private float nextSendTime;
    private bool sentStop;
    private NitroxVector3 lastPosition;
    private NitroxQuaternion lastBodyRotation;
    private NitroxQuaternion lastAimingRotation;
    private float lastSentTime;

    public bool ShouldSend(NitroxVector3 position, NitroxQuaternion bodyRotation, NitroxQuaternion aimingRotation, float speed, float now)
    {
        bool moved = !hasSent ||
                     NitroxVector3.Distance(lastPosition, position) > MINIMAL_MOVEMENT ||
                     AngleBetween(lastBodyRotation, bodyRotation) > MINIMAL_ROTATION ||
                     AngleBetween(lastAimingRotation, aimingRotation) > MINIMAL_ROTATION;
        bool standingStill = speed < STANDING_STILL_SPEED;

        bool send;
        if (moved || !standingStill)
        {
            send = true;
            sentStop = false;
        }
        else if (!sentStop)
        {
            // The last packet tells the others the player stopped, with no speed
            send = true;
            sentStop = true;
        }
        else
        {
            send = now - lastSentTime >= RESYNC_PERIOD;
        }

        if (send && hasSent && now < nextSendTime - SEND_TIME_TOLERANCE)
        {
            return false;
        }

        if (send)
        {
            hasSent = true;
            nextSendTime = Math.Max(nextSendTime + 1f / MAX_SENDS_PER_SECOND, now);
            lastPosition = position;
            lastBodyRotation = bodyRotation;
            lastAimingRotation = aimingRotation;
            lastSentTime = now;
        }
        return send;
    }

    // For when the movement was sent another way for a while (walking in a Cyclops, then outside it).
    public void Reset()
    {
        hasSent = false;
        sentStop = false;
    }

    // The receiver places a stopped body exactly instead of leaving it a speed it would keep forever.
    public static bool IsStop(float speed) => speed < STANDING_STILL_SPEED;

    internal static float AngleBetween(NitroxQuaternion a, NitroxQuaternion b)
    {
        float dot = Math.Abs(a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W);
        return (float)(2d * Math.Acos(Math.Min(1f, dot)) * 180d / Math.PI);
    }
}

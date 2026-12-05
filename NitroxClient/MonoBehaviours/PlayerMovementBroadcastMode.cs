namespace NitroxClient.MonoBehaviours;

internal enum PlayerMovementBroadcastMode
{
    SUPPRESSED,

    NORMAL,

    // The camera is at the drone; the body stands at the room's screen
    SCANNER_CAMERA_ANCHOR
}

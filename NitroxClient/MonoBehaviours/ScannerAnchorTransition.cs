namespace NitroxClient.MonoBehaviours;

// What changed since the last frame about the Scanner Room camera the local player flies
internal enum ScannerAnchorTransition
{
    NONE,
    ENTER,

    SWITCH,

    IDENTIFIED,

    EXIT
}

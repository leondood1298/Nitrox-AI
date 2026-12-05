using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// The digest and the values the diagnostics print, so a changed digest can be explained from the log alone
internal readonly record struct ScannerRoomStateSnapshot(
    string Fingerprint,
    string CanonicalState,
    int CameraCount,
    string ScanTarget,
    int NodesScanned,
    long MetadataGeneration,
    bool FabricatorActive,
    NitroxId? LeftDockCameraId = null,
    NitroxId? RightDockCameraId = null);

using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

internal readonly record struct ScannerRoomStateSnapshot(
    string Fingerprint,
    string CanonicalState,
    int CameraCount,
    string ScanTarget,
    int NodesScanned,
    long MetadataGeneration,
    NitroxId? RightDockCameraId = null);

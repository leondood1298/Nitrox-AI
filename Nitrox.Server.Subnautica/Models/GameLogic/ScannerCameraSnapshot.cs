using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// State is replaced as a whole and never changed, so it is safe to keep
internal sealed record ScannerCameraSnapshot(NitroxId Id, MapRoomCameraMetadata State, NitroxVector3? Position = null);

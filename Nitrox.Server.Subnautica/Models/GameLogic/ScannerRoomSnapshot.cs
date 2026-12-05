using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// Room is a copy nothing else refers to, so it can be read and serialized without holding anything
internal sealed record ScannerRoomSnapshot(MapRoomEntity Room, int ScanResultCount = 0, int ScanTypeCount = 0);

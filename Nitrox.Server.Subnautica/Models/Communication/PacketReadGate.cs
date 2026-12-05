using System.Collections.Concurrent;
using System.Collections.Generic;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Communication;

/// <summary>
///     Decides from a packet's type and size alone whether the server reads it: anything on the open port can send
///     anything before a password is checked. A session that has not joined may send only small anonymous packets.
/// </summary>
internal sealed class PacketReadGate(PacketRegistryService packetRegistryService, IOptions<SubnauticaServerOptions> options)
{
    public const int DEFAULT_MAX_BYTES = 64 * 1024;

    public const int NOT_JOINED_MAX_BYTES = 4 * 1024;

    /// <summary>Room for the ids and lengths around a packet's large part.</summary>
    private const int ENVELOPE_BYTES = 4 * 1024;

    private const int LARGE_MAX_BYTES = 1024 * 1024;
    private const int MEDIUM_MAX_BYTES = 256 * 1024;

    private static readonly Dictionary<Type, int> maxBytesByType = new()
    {
        // A base's cells and pieces, or an entity with all it holds
        [typeof(PlaceBase)] = LARGE_MAX_BYTES,
        [typeof(UpdateBase)] = LARGE_MAX_BYTES,
        [typeof(PlaceGhost)] = LARGE_MAX_BYTES,
        [typeof(PlaceModule)] = LARGE_MAX_BYTES,
        [typeof(PieceDeconstructed)] = LARGE_MAX_BYTES,
        [typeof(BaseDeconstructed)] = LARGE_MAX_BYTES,
        [typeof(WaterParkDeconstructed)] = LARGE_MAX_BYTES,
        [typeof(LargeWaterParkDeconstructed)] = LARGE_MAX_BYTES,
        [typeof(EntitySpawnedByClient)] = LARGE_MAX_BYTES,
        // Lists that grow with what a player sees or simulates
        [typeof(EntityTransformUpdates)] = MEDIUM_MAX_BYTES,
        [typeof(CellVisibilityChanged)] = MEDIUM_MAX_BYTES,
        [typeof(MapRoomScanReport)] = MEDIUM_MAX_BYTES,
        [typeof(MapRoomScanTypesReport)] = MEDIUM_MAX_BYTES,
        [typeof(MapRoomCameraPreview)] = MapRoomCameraPreviewImage.MAX_ENCODED_BYTES + ENVELOPE_BYTES
    };

    private readonly ConcurrentDictionary<Type, bool> hasAnonymousProcessorByType = new();

    public enum Verdict
    {
        READ,

        /// <summary>Leave it unread; the sender may stay.</summary>
        SKIP,

        REFUSE
    }

    public Verdict Check(Type? packetType, int length, bool hasJoined)
    {
        bool hasAnonymousProcessor = packetType != null &&
                                     hasAnonymousProcessorByType.GetOrAdd(packetType, type => typeof(IAnonPacketProcessor).IsAssignableFrom(packetRegistryService.GetProcessor(type).InterfaceType));
        return Decide(packetType, length, hasJoined, hasAnonymousProcessor, packetType == null ? 0 : MaxBytesOf(packetType));
    }

    public int MaxBytesOf(Type packetType)
    {
        if (packetType == typeof(PictureFrameUpload))
        {
            // The store refuses a picture over its own limit with a message the player sees
            return (int)Math.Min(int.MaxValue, options.Value.PictureFrameMaxKilobytes * 1024L + ENVELOPE_BYTES);
        }
        return maxBytesByType.GetValueOrDefault(packetType, DEFAULT_MAX_BYTES);
    }

    internal static Verdict Decide(Type? packetType, int length, bool hasJoined, bool hasAnonymousProcessor, int maxBytes)
    {
        if (packetType == null)
        {
            return Verdict.REFUSE;
        }
        if (!hasJoined)
        {
            if (length > NOT_JOINED_MAX_BYTES)
            {
                return Verdict.REFUSE;
            }
            return hasAnonymousProcessor ? Verdict.READ : Verdict.SKIP;
        }
        return length > maxBytes ? Verdict.SKIP : Verdict.READ;
    }
}

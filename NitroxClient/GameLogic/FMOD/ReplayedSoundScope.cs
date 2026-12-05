using System;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;

namespace NitroxClient.GameLogic.FMOD;

/// <summary>
///     Marks sounds we play to repeat what a remote player did: they are not sent on again, and a non-positional one is
///     faded by distance.
/// </summary>
public readonly struct ReplayedSoundScope : IDisposable
{
    private static int depth;

    public static bool IsActive => depth > 0;

    private readonly PacketSuppressor<FMODAssetPacket, FMODEventInstancePacket, FMODCustomEmitterPacket, FootstepPacket, FMODStudioEmitterPacket> suppressor;

    private ReplayedSoundScope(PacketSuppressor<FMODAssetPacket, FMODEventInstancePacket, FMODCustomEmitterPacket, FootstepPacket, FMODStudioEmitterPacket> suppressor)
    {
        this.suppressor = suppressor;
    }

    public static ReplayedSoundScope Enter()
    {
        depth++;
        return new ReplayedSoundScope(FMODSystem.SuppressSendingSounds());
    }

    public void Dispose()
    {
        if (depth > 0)
        {
            depth--;
        }
        suppressor.Dispose();
    }
}

using System;
using Nitrox.Model.GameLogic.FMOD;
using UnityEngine;

namespace NitroxClient.GameLogic.FMOD;

/// <summary>
///     Sounds played from animation events. On a remote player's body a whitelisted sound is that client's to send, so our copy
///     stays silent; world objects are animated on every client, so each plays the sound itself.
/// </summary>
public static class WorldAnimationSounds
{
    public static IDisposable Begin(Component source, FMODAsset asset, FMODWhitelist whitelist)
    {
        if (!source)
        {
            return null;
        }
        bool localPlayers = Player.main && source.transform.IsChildOf(Player.main.transform);
        return Decide(localPlayers, FMODSystem.IsOnRemotePlayer(source), asset && whitelist.IsWhitelisted(asset.path)) switch
        {
            Handling.SILENT => new DelayedSilentReplay.Silence(),
            Handling.REPLAYED => ReplayedSoundScope.Enter(),
            _ => null
        };
    }

    public enum Handling
    {
        AS_USUAL,

        /// <summary>Played here, not sent, a non-positional one faded by distance.</summary>
        REPLAYED,

        SILENT
    }

    public static Handling Decide(bool onLocalPlayer, bool onRemotePlayer, bool whitelisted)
    {
        if (onLocalPlayer)
        {
            return Handling.AS_USUAL;
        }
        return onRemotePlayer && whitelisted ? Handling.SILENT : Handling.REPLAYED;
    }
}

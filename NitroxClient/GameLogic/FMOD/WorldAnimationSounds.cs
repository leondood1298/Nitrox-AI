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
        if (Player.main && source.transform.IsChildOf(Player.main.transform))
        {
            return null;
        }
        if (FMODSystem.IsOnRemotePlayer(source) && asset && whitelist.IsWhitelisted(asset.path))
        {
            return new DelayedSilentReplay.Silence();
        }
        // Played here, not sent, a non-positional one faded by distance
        return ReplayedSoundScope.Enter();
    }
}

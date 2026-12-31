using System.Runtime.CompilerServices;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Silences the base power voice of relays created during the initial sync until the restored power has settled.
/// </summary>
public sealed class BasePowerRelayAudioSuppressor
{
    private const float LOAD_SETTLE_SECONDS = 2f;

    private readonly ConditionalWeakTable<BasePowerRelay, LoadWindow> loadWindows = new();

    public void TrackIfLoading(BasePowerRelay relay)
    {
        if (Multiplayer.Active && !(Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted))
        {
            loadWindows.Remove(relay);
            loadWindows.Add(relay, new LoadWindow(Time.time + LOAD_SETTLE_SECONDS));
        }
    }

    /// <returns>False when a voice callback must be skipped for this relay.</returns>
    public bool ShouldPlay(BasePowerRelay relay)
    {
        if (!loadWindows.TryGetValue(relay, out LoadWindow? window))
        {
            return true;
        }
        if (!(Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted) || Time.time < window.SuppressUntil)
        {
            return false;
        }
        loadWindows.Remove(relay);
        return true;
    }

    private sealed record LoadWindow(float SuppressUntil);
}

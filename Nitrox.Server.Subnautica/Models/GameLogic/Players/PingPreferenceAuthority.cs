using System;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Players;

/// <summary>
///     Bounds the ping preferences a client sends and drops those of entities that are gone.
/// </summary>
internal static class PingPreferenceAuthority
{
    // A ping key is a Nitrox id (36 characters) or a story signal's description key
    public const int MAX_KEY_LENGTH = 128;

    public const int MAX_ENTRIES = 2048;

    public static bool TryAccept(IDictionary<string, PingInstancePreference> preferences, string? key, bool visible, int color)
    {
        if (string.IsNullOrEmpty(key) || key.Length > MAX_KEY_LENGTH)
        {
            return false;
        }
        if (!preferences.ContainsKey(key) && preferences.Count >= MAX_ENTRIES)
        {
            return false;
        }
        preferences[key] = new PingInstancePreference(color, visible);
        return true;
    }

    // Keys that are no Nitrox id (story signals) are kept
    public static int RemoveGone(IDictionary<string, PingInstancePreference> preferences, Func<NitroxId, bool> exists)
    {
        List<string> gone = preferences.Keys.Where(key => Guid.TryParse(key, out Guid guid) && !exists(new NitroxId(guid))).ToList();
        foreach (string key in gone)
        {
            preferences.Remove(key);
        }
        return gone.Count;
    }
}

using System.Collections.Generic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace NitroxClient.GameLogic;

/// <summary>
///     The local player's ping colours and visibility, updated with every change we send: a ping enabled again gets them applied anew.
/// </summary>
public class PingPreferences
{
    private readonly Dictionary<string, PingInstancePreference> preferences = [];

    public void Load(IDictionary<string, PingInstancePreference> fromServer)
    {
        preferences.Clear();
        foreach (KeyValuePair<string, PingInstancePreference> preference in fromServer)
        {
            preferences[preference.Key] = new PingInstancePreference(preference.Value.Color, preference.Value.Visible);
        }
    }

    public bool TryGet(string key, out PingInstancePreference preference) => preferences.TryGetValue(key, out preference);

    public void Remember(string key, bool visible, int color)
    {
        preferences[key] = new PingInstancePreference(color, visible);
    }
}

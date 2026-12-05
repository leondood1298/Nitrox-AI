using System.Collections.Generic;
using Nitrox.Model.Core;
using NitroxClient.MonoBehaviours.Gui.HUD;
using UnityEngine;

namespace NitroxClient.GameLogic.HUD;

public class PlayerVitalsManager
{
    private readonly Dictionary<SessionId, RemotePlayerVitals> vitalsBySessionId = new();

    public RemotePlayerVitals CreateOrFindForPlayer(RemotePlayer remotePlayer)
    {
        // A body made again (RemotePlayer.EnsureBody) took the bars of the lost one with it
        if (!vitalsBySessionId.TryGetValue(remotePlayer.SessionId, out RemotePlayerVitals vitals) || !vitals)
        {
            vitalsBySessionId[remotePlayer.SessionId] = vitals = RemotePlayerVitals.CreateForPlayer(remotePlayer);
        }
        return vitals;
    }

    public void RemoveForPlayer(SessionId sessionId)
    {
        if (vitalsBySessionId.TryGetValue(sessionId, out RemotePlayerVitals vitals))
        {
            vitalsBySessionId.Remove(sessionId);
            // The bars hang under the body: gone with it if something else destroyed it, or never made
            if (vitals)
            {
                Object.Destroy(vitals.gameObject);
            }
        }
    }

    public bool TryFindForPlayer(SessionId sessionId, out RemotePlayerVitals vitals)
    {
        return vitalsBySessionId.TryGetValue(sessionId, out vitals);
    }
}

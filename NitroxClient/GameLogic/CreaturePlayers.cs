using System;
using System.Collections.Generic;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     The local and remote players a creature notices. Several of the game's behaviours only look at Player.main; their patches ask here instead.
/// </summary>
public static class CreaturePlayers
{
    public static List<GameObject> Attackable(PlayerManager playerManager)
    {
        List<GameObject> players = [];
        Player player = Player.main;
        if (player && player.CanBeAttacked())
        {
            players.Add(player.gameObject);
        }
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            if (remotePlayer.Body && remotePlayer.Body.activeInHierarchy && remotePlayer.CanBeAttacked() && remotePlayer.LiveMixin && remotePlayer.LiveMixin.IsAlive())
            {
                players.Add(remotePlayer.Body);
            }
        }
        return players;
    }

    public static GameObject? NearestAttackable(PlayerManager playerManager, Vector3 from, float maxDistance, Func<GameObject, bool>? accept = null)
    {
        List<GameObject> players = Attackable(playerManager);
        List<float> distances = new(players.Count);
        List<bool> accepted = new(players.Count);
        foreach (GameObject player in players)
        {
            distances.Add(Vector3.Distance(from, player.transform.position));
            accepted.Add(accept == null || accept(player));
        }
        int nearest = NearestIndex(distances, accepted, maxDistance);
        return nearest >= 0 ? players[nearest] : null;
    }

    /// <returns>The nearest player, alive or not; far away when there is none.</returns>
    public static Vector3 NearestPosition(PlayerManager playerManager, Vector3 from)
    {
        Vector3 nearest = Player.main ? Player.main.transform.position : new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        float nearestSqr = (nearest - from).sqrMagnitude;
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            if (!remotePlayer.Body || !remotePlayer.Body.activeInHierarchy)
            {
                continue;
            }
            Vector3 position = remotePlayer.Body.transform.position;
            float sqr = (position - from).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = position;
            }
        }
        return nearest;
    }

    public static Vector3 EyePosition(GameObject player)
    {
        if (Player.main && player == Player.main.gameObject && MainCamera.camera)
        {
            return MainCamera.camera.transform.position;
        }
        return player.transform.position;
    }

    public static int NearestIndex(IReadOnlyList<float> distances, IReadOnlyList<bool> accepted, float maxDistance)
    {
        int nearest = -1;
        for (int i = 0; i < distances.Count; i++)
        {
            if (!accepted[i] || distances[i] > maxDistance || (nearest >= 0 && distances[i] >= distances[nearest]))
            {
                continue;
            }
            nearest = i;
        }
        return nearest;
    }
}

using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.GameLogic.FMOD;
using Nitrox.Model.Helper;
using Nitrox.Model.Subnautica.MultiplayerSession;
using NitroxClient.GameLogic.HUD;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.MonoBehaviours.Discord;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class PlayerManager(PlayerModelManager playerModelManager, PlayerVitalsManager playerVitalsManager, FMODWhitelist fmodWhitelist)
{
    private readonly PlayerModelManager playerModelManager = playerModelManager;
    private readonly PlayerVitalsManager playerVitalsManager = playerVitalsManager;
    private readonly FMODWhitelist fmodWhitelist = fmodWhitelist;
    private readonly Dictionary<SessionId, RemotePlayer> sessionsById = [];
    public readonly Dictionary<SessionId, PendingJoin> PendingJoins = [];

    public OnCreateDelegate OnCreate;
    public OnRemoveDelegate OnRemove;

    // Once the body exists and carries the player's id, some time after OnCreate.
    public OnBodyCreatedDelegate OnBodyCreated;

    public Optional<RemotePlayer> Find(SessionId sessionId)
    {
        sessionsById.TryGetValue(sessionId, out RemotePlayer player);
        return Optional.OfNullable(player);
    }

    public bool TryFind(SessionId sessionId, out RemotePlayer remotePlayer) => sessionsById.TryGetValue(sessionId, out remotePlayer);

    public Optional<RemotePlayer> Find(NitroxId playerNitroxId)
    {
        RemotePlayer remotePlayer = sessionsById.Select(idToPlayer => idToPlayer.Value)
                                               .FirstOrDefault(player => player.PlayerContext.PlayerNitroxId == playerNitroxId);

        return Optional.OfNullable(remotePlayer);
    }

    public IEnumerable<RemotePlayer> GetAll()
    {
        return sessionsById.Values;
    }

    public HashSet<GameObject> GetAllPlayerObjects()
    {
        HashSet<GameObject> remotePlayerObjects = GetAll()
                                                  .Select(player => player.Body)
                                                  .Where(body => body != null)
                                                  .ToSet();
        if (Player.mainObject != null)
        {
            remotePlayerObjects.Add(Player.mainObject);
        }
        return remotePlayerObjects;
    }

    public RemotePlayer Create(PlayerContext playerContext)
    {
        Validate.NotNull(playerContext);

        // Can happen that player is already known if both join queue & initial sync happen.
        if (sessionsById.TryGetValue(playerContext.SessionId, out RemotePlayer alreadyAddedPlayer))
        {
            return alreadyAddedPlayer;
        }

        RemotePlayer remotePlayer = new(playerContext, playerModelManager, playerVitalsManager, fmodWhitelist);

        sessionsById.Add(remotePlayer.SessionId, remotePlayer);
        remotePlayer.BodyRebuilt += BodyCreated;
        OnCreate(remotePlayer.SessionId, remotePlayer);

        DiscordClient.UpdatePartySize(GetTotalPlayerCount());

        return remotePlayer;
    }

    public void BodyCreated(RemotePlayer remotePlayer)
    {
        OnBodyCreated?.Invoke(remotePlayer);
    }

    public void RemovePlayer(SessionId sessionId)
    {
        playerVitalsManager.RemoveForPlayer(sessionId);
        if (TryFind(sessionId, out RemotePlayer remotePlayer))
        {
            // The player is removed even if leaving what they were in fails
            try
            {
                remotePlayer.PlayerDisconnectEvent.Trigger(remotePlayer);
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, $"Error while {remotePlayer.PlayerName} was leaving what they were in");
            }
            // Forgotten first, so a body that cannot be cleaned up leaves no ghost for a reconnect to double
            sessionsById.Remove(sessionId);
            try
            {
                remotePlayer.Destroy();
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, $"Could not clean up the body of {remotePlayer.PlayerName}");
            }
            OnRemove(sessionId, remotePlayer);

            DiscordClient.UpdatePartySize(GetTotalPlayerCount());
            Log.Info($"{remotePlayer.PlayerName} disconnected");
            Log.InGame(Language.main.Get("Nitrox_PlayerDisconnected").Replace("{PLAYER}", remotePlayer.PlayerName));
        }
    }

    public void SchedulePlayerRemoval(SessionId sessionId)
    {
        if (PendingJoins.TryGetValue(sessionId, out PendingJoin pendingJoin))
        {
            pendingJoin.RemovalScheduled = true;
            return;
        }

        RemovePlayer(sessionId);
    }

    public Transform? FindNearestHandHolding<T>(Vector3 position) where T : PlayerTool
    {
        Transform? nearestHand = null;
        float nearestDistance = float.MaxValue;
        foreach (RemotePlayer player in sessionsById.Values)
        {
            // A drawn tool hangs from the attach point; a holstered one is moved back into the inventory
            if (!player.ItemAttachPoint || !player.ItemAttachPoint.GetComponentInChildren<T>())
            {
                continue;
            }
            float distance = Vector3.Distance(position, player.ItemAttachPoint.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestHand = player.ItemAttachPoint;
            }
        }
        return nearestHand;
    }

    /// <returns>Remote players + You => X + 1</returns>
    public int GetTotalPlayerCount() => sessionsById.Count + 1;

    public delegate void OnCreateDelegate(SessionId sessionId, RemotePlayer remotePlayer);
    public delegate void OnRemoveDelegate(SessionId sessionId, RemotePlayer remotePlayer);
    public delegate void OnBodyCreatedDelegate(RemotePlayer remotePlayer);
    public class PendingJoin
    {
        public bool RemovalScheduled;
    }
}

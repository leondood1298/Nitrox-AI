using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Cuddlefish follows, or stays for, whoever last told it to (CuteFishHandTarget), kept in <see cref="CuteFishMetadata" />.
/// </summary>
public sealed class CuteFishes(Entities entities, SimulationOwnership simulationOwnership, PlayerManager playerManager, CreatureInfections creatureInfections)
{
    private readonly Entities entities = entities;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly PlayerManager playerManager = playerManager;
    private readonly CreatureInfections creatureInfections = creatureInfections;

    private readonly Dictionary<NitroxId, NitroxId> leaderIdByFishId = [];

    // Called after CuteFishHandTarget.PlayCommandAnimation toggled whether the fish follows
    public void Commanded(CuteFish cuteFish)
    {
        if (!cuteFish.TryGetNitroxId(out NitroxId fishId) || !Player.main || !Player.main.TryGetNitroxId(out NitroxId playerId))
        {
            return;
        }
        leaderIdByFishId[fishId] = playerId;
        entities.BroadcastMetadataUpdate(fishId, new CuteFishMetadata(cuteFish.followingPlayer, Optional.Of(playerId), creatureInfections.GetDecidedAmount(cuteFish),
                                                                      creatureInfections.GetDecidedEnzymeEndTime(cuteFish)));
    }

    public void ApplyState(CuteFish cuteFish, CuteFishMetadata metadata)
    {
        if (cuteFish.TryGetNitroxId(out NitroxId fishId))
        {
            if (metadata.LeaderId.HasValue)
            {
                leaderIdByFishId[fishId] = metadata.LeaderId.Value;
            }
            else
            {
                leaderIdByFishId.Remove(fishId);
            }
        }
        if (cuteFish.followingPlayer != metadata.FollowingPlayer)
        {
            cuteFish.followingPlayer = metadata.FollowingPlayer;
        }
    }

    /// <summary>
    ///     CreatureFollowPlayer.ScheduledUpdate puts the leash in front of Player.main. Only the simulating client moves it, toward the leader, who may be a remote player.
    /// </summary>
    public bool MayFollowLocalPlayer(CreatureFollowPlayer follow)
    {
        Creature creature = follow.creature;
        if (!creature || !creature.TryGetNitroxId(out NitroxId creatureId))
        {
            return true;
        }
        if (!simulationOwnership.HasAnyLockType(creatureId))
        {
            return false;
        }
        if (!TryGetRemoteLeader(creatureId, out GameObject leaderBody))
        {
            return true;
        }
        if (Time.time > follow.timeNextUpdate)
        {
            follow.timeNextUpdate = Time.time + follow.updateInterval;
            Vector3 leash = leaderBody.transform.position + leaderBody.transform.forward * follow.distanceToPlayer;
            leash.y = Mathf.Min(leash.y, follow.maxYPos);
            creature.leashPosition = leash;
        }
        return false;
    }

    /// <summary>
    ///     CuteFish.WarpToPlayer brings the fish next to Player.main: only on the simulating client, and only when the local player is the leader.
    /// </summary>
    public bool MayWarpToLocalPlayer(CuteFish cuteFish)
    {
        if (!cuteFish.TryGetNitroxId(out NitroxId fishId))
        {
            return true;
        }
        return simulationOwnership.HasAnyLockType(fishId) && !TryGetRemoteLeader(fishId, out _);
    }

    private bool TryGetRemoteLeader(NitroxId fishId, out GameObject leaderBody)
    {
        leaderBody = null;
        if (!leaderIdByFishId.TryGetValue(fishId, out NitroxId leaderId) || (Player.main && Player.main.TryGetNitroxId(out NitroxId localPlayerId) && localPlayerId == leaderId))
        {
            return false;
        }
        Optional<RemotePlayer> leader = playerManager.Find(leaderId);
        if (!leader.HasValue || !leader.Value.Body)
        {
            return false;
        }
        leaderBody = leader.Value.Body;
        return true;
    }
}

using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic
{
    internal sealed class SimulationOwnershipData
    {
        public struct PlayerLock
        {
            public Player Player { get; }
            public SimulationLockType LockType { get; set; }

            public PlayerLock(Player player, SimulationLockType lockType)
            {
                Player = player;
                LockType = lockType;
            }
        }

        public readonly record struct RevokedLock(NitroxId EntityId, PlayerLock Lock);

        Dictionary<NitroxId, PlayerLock> playerLocksById = new Dictionary<NitroxId, PlayerLock>();

        public void ForceAcquire(NitroxId entityId, Player player, SimulationLockType requestedLock)
        {
            lock (playerLocksById)
            {
                playerLocksById[entityId] = new(player, requestedLock);
            }
        }

        public bool TryAcquire(NitroxId id, Player player, SimulationLockType requestedLock)
        {
            return TryAcquire(id, player, requestedLock, preserveExistingExclusive: false, out _);
        }

        /// <summary>
        ///     Does not weaken an exclusive lock the same player already has: cell visibility and global-root assignment
        ///     are refreshes, not a request to stop interactive control.
        /// </summary>
        public bool TryAcquirePreservingExistingExclusive(NitroxId id, Player player,
            SimulationLockType requestedLock, out PlayerLock acquiredLock)
        {
            return TryAcquire(id, player, requestedLock, preserveExistingExclusive: true, out acquiredLock);
        }

        private bool TryAcquire(NitroxId id, Player player, SimulationLockType requestedLock,
            bool preserveExistingExclusive, out PlayerLock acquiredLock)
        {
            lock (playerLocksById)
            {
                // If no one is simulating then acquire a lock for this player
                if (!playerLocksById.TryGetValue(id, out PlayerLock playerLock))
                {
                    acquiredLock = new PlayerLock(player, requestedLock);
                    playerLocksById[id] = acquiredLock;
                    return true;
                }

                // If this player owns the lock then they are already simulating
                if (playerLock.Player == player)
                {
                    acquiredLock = preserveExistingExclusive &&
                                   playerLock.LockType == SimulationLockType.EXCLUSIVE &&
                                   requestedLock == SimulationLockType.TRANSIENT
                        ? playerLock
                        : new PlayerLock(player, requestedLock);
                    playerLocksById[id] = acquiredLock;
                    return true;
                }

                // If the current lock owner has a transient lock then only override if we are requesting exclusive access
                if (playerLock.LockType == SimulationLockType.TRANSIENT && requestedLock == SimulationLockType.EXCLUSIVE)
                {
                    acquiredLock = new PlayerLock(player, requestedLock);
                    playerLocksById[id] = acquiredLock;
                    return true;
                }

                // We must be requesting a transient lock and the owner already has a lock (either transient or exclusive).
                // there is no way to break it so we will return false.
                acquiredLock = playerLock;
                return false;
            }
        }

        /// <summary>
        ///     Only if the lock is still as it was seen (transient, or none when <paramref name="expectedHolder" /> is null):
        ///     meanwhile a player may have started to pilot or control the entity.
        /// </summary>
        public bool TryTransferTransient(NitroxId id, Player? expectedHolder, Player newHolder)
        {
            lock (playerLocksById)
            {
                if (playerLocksById.TryGetValue(id, out PlayerLock playerLock))
                {
                    if (playerLock.LockType != SimulationLockType.TRANSIENT || playerLock.Player != expectedHolder)
                    {
                        return false;
                    }
                }
                else if (expectedHolder != null)
                {
                    return false;
                }
                playerLocksById[id] = new PlayerLock(newHolder, SimulationLockType.TRANSIENT);
                return true;
            }
        }

        public bool RevokeIfOwner(NitroxId id, Player player)
        {
            return RevokeIfOwner(id, player, out _);
        }

        public bool RevokeIfOwner(NitroxId id, Player player, out PlayerLock revokedLock)
        {
            lock (playerLocksById)
            {
                if (playerLocksById.TryGetValue(id, out PlayerLock playerLock) && playerLock.Player == player)
                {
                    playerLocksById.Remove(id);
                    revokedLock = playerLock;
                    return true;
                }

                revokedLock = default;
                return false;
            }
        }

        public List<NitroxId> RevokeAllForOwner(SessionId sessionId)
        {
            return RevokeAllLocksForOwner(sessionId).Select(revoked => revoked.EntityId).ToList();
        }

        public List<RevokedLock> GetLocksForOwner(SessionId sessionId)
        {
            lock (playerLocksById)
            {
                return playerLocksById
                       .Where(entry => entry.Value.Player.SessionId == sessionId)
                       .Select(entry => new RevokedLock(entry.Key, entry.Value))
                       .ToList();
            }
        }

        public List<RevokedLock> GetLocks()
        {
            lock (playerLocksById)
            {
                return playerLocksById.Select(entry => new RevokedLock(entry.Key, entry.Value)).ToList();
            }
        }

        public List<RevokedLock> RevokeAllLocksForOwner(SessionId sessionId)
        {
            lock (playerLocksById)
            {
                List<RevokedLock> revokedLocks = [];

                foreach (KeyValuePair<NitroxId, PlayerLock> idWithPlayerLock in playerLocksById)
                {
                    if (idWithPlayerLock.Value.Player.SessionId == sessionId)
                    {
                        revokedLocks.Add(new RevokedLock(idWithPlayerLock.Key, idWithPlayerLock.Value));
                    }
                }

                foreach (RevokedLock revokedLock in revokedLocks)
                {
                    playerLocksById.Remove(revokedLock.EntityId);
                }

                return revokedLocks;
            }
        }

        public bool RevokeOwnerOfId(NitroxId id)
        {
            return RevokeOwnerOfId(id, out _);
        }

        public bool RevokeOwnerOfId(NitroxId id, out PlayerLock revokedLock)
        {
            lock (playerLocksById)
            {
                if (playerLocksById.Remove(id, out PlayerLock playerLock))
                {
                    revokedLock = playerLock;
                    return true;
                }
                revokedLock = default;
                return false;
            }
        }

        public Player? GetPlayerForLock(NitroxId id)
        {
            lock (playerLocksById)
            {
                if (playerLocksById.TryGetValue(id, out PlayerLock playerLock))
                {
                    return playerLock.Player;
                }
            }
            return null;
        }

        public bool TryGetLock(NitroxId id, out PlayerLock playerLock)
        {
            lock (playerLocksById)
            {
                return playerLocksById.TryGetValue(id, out playerLock);
            }
        }

        /// <summary>
        ///     Runs while ownership cannot change. The callback may synchronously enqueue a packet but must not block.
        /// </summary>
        public TResult ExecuteForOwner<TResult>(Player player, IEnumerable<NitroxId> ids,
            Func<HashSet<NitroxId>, TResult> action)
        {
            lock (playerLocksById)
            {
                HashSet<NitroxId> ownedIds = ids
                    .Where(id => playerLocksById.TryGetValue(id, out PlayerLock playerLock) && playerLock.Player == player)
                    .ToHashSet();
                return action(ownedIds);
            }
        }
    }
}

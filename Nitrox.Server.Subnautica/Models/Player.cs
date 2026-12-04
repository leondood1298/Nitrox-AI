using System.Collections.Concurrent;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models
{
    internal sealed class Player
    {
        private const ushort OFFLINE_SESSION_ID = 0;

        private readonly ThreadSafeSet<AbsoluteEntityCell> visibleCells;
        private readonly ConcurrentDictionary<NitroxId, DateTimeOffset> missingReportedAtById = new();
        private readonly ConcurrentDictionary<NitroxId, DateTimeOffset> sentAgainAtById = new();

        private ushort sessionId;

        public ThreadSafeList<NitroxTechType> UsedItems { get; }
        public Optional<NitroxId>[] QuickSlotsBindingIds { get; set; }

        public PlayerContext? PlayerContext { get; set; }
        /// <inheritdoc cref="Nitrox.Model.Core.PeerId" />
        public PeerId PeerId { get; init; }

        /// <inheritdoc cref="Nitrox.Model.Core.SessionId" />
        public SessionId SessionId
        {
            get => Interlocked.CompareExchange(ref sessionId, OFFLINE_SESSION_ID, OFFLINE_SESSION_ID);
            set => Interlocked.Exchange(ref sessionId, value);
        }

        public bool IsOnline
        {
            get => SessionId != OFFLINE_SESSION_ID;
            set
            {
                if (value)
                {
                    throw new InvalidOperationException($"{nameof(Player)} cannot be put in an online state without a {nameof(SessionId)}!");
                }
                SessionId = OFFLINE_SESSION_ID;
            }
        }

        public string Name { get; }

        /// <summary>
        ///     The public key this name first joined with (see <see cref="Nitrox.Model.MultiplayerSession.PlayerIdentityProof" />),
        ///     or null if no key is tied to the name yet. A player who joins with this name and another key is refused.
        /// </summary>
        public string? IdentityPublicKey { get; set; }

        /// <summary>
        ///     True if this session proved it holds the key the name was already tied to, rather than tying a free name to
        ///     its key. Only then is <see cref="GrantedPermissions" /> trusted (see <see cref="GameLogic.PlayerRanks" />).
        /// </summary>
        public bool IdentityVerifiedThisSession { get; set; }

        /// <summary>
        ///     The rank given to this player by op, deop, promote or /login, kept across joins; null if none was given and
        ///     the server's default applies. <see cref="Permissions" /> is the rank in effect now.
        /// </summary>
        public Perms? GrantedPermissions { get; set; }

        /// <summary>
        ///     Kept across joins, so that leaving and coming back does not lift a mute.
        /// </summary>
        public bool IsMuted { get; set; }

        public bool IsPermaDeath { get; set; }
        public NitroxVector3 Position { get; set; }
        public NitroxQuaternion Rotation { get; set; }
        public NitroxId GameObjectId { get; set; }
        public Optional<NitroxId> SubRootId { get; set; }
        public Perms Permissions { get; set; }
        public PlayerStatsData Stats { get; set; }
        public SubnauticaGameMode GameMode { get; set; }

        /// <summary>
        ///     Changes the player's game mode, also in the connection's context that players who join later are sent.
        /// </summary>
        public void SetGameMode(SubnauticaGameMode gameMode)
        {
            GameMode = gameMode;
            if (PlayerContext != null)
            {
                PlayerContext.GameMode = gameMode;
            }
        }
        public NitroxVector3? LastStoredPosition { get; set; }
        public Optional<NitroxId> LastStoredSubRootID { get; set; }
        public ThreadSafeDictionary<string, float> PersonalCompletedGoalsWithTimestamp { get; }
        public ThreadSafeDictionary<string, PingInstancePreference> PingInstancePreferences { get; set; }
        public ThreadSafeList<int> PinnedRecipePreferences { get; set; }
        public ThreadSafeDictionary<string, NitroxId> EquippedItems { get; set; }
        public ThreadSafeSet<NitroxId> OutOfCellVisibleEntities { get; set; } = [];
        /// <summary>
        ///     The PDA's unread markers of this player. A brand-new player has none, like a new game.
        /// </summary>
        public ThreadSafeSet<PdaNotification> UnreadPdaNotifications { get; set; } = [];
        /// <summary>
        ///     False while the player is still loading the world. Entities handed to such a player are not simulated
        ///     until it is done, so players who are already in the world are preferred.
        /// </summary>
        public bool HasFinishedInitialSync { get; set; }

        /// <summary>
        ///     Where the player was when the server last looked at who should simulate the vehicles and bases around
        ///     them (see <c>EntitySimulation.HandOverBySurroundings</c>); null in a new session.
        /// </summary>
        public NitroxVector3? LastSurroundingsCheckPosition { get; set; }

        /// <summary>
        ///     False until the game has said in this session where the player is. A new player's
        ///     <see cref="Position" /> is the world's origin until then, which is a real place others can be near.
        /// </summary>
        public bool HasReportedPosition { get; set; }

        /// <summary>
        ///     What this player's game reported about the world around each Seamoth and Prawn Suit. Cleared when a
        ///     session starts or ends.
        /// </summary>
        public GameLogic.Entities.ReportedVehicleSurroundings ReportedVehicleSurroundings { get; } = new();

        /// <summary>
        ///     Where this player died and has not been back since, each shown to them alone as a beacon. Kept so that the
        ///     beacons are still there after the player rejoins.
        /// </summary>
        public ThreadSafeList<NitroxVector3> DeathMarkers { get; } = new();
        public bool InPrecursor { get; set; }
        public bool DisplaySurfaceWater { get; set; }

        public PlayerEntity Entity { get; set; }

        public Player(PeerId peerId, SessionId sessionId, string name, bool isPermaDeath, PlayerContext? playerContext,
                      NitroxVector3 position, NitroxQuaternion rotation, NitroxId playerId, Optional<NitroxId> subRootId, Perms perms, PlayerStatsData stats, SubnauticaGameMode gameMode,
                      IEnumerable<NitroxTechType> usedItems, Optional<NitroxId>[] quickSlotsBindingIds,
                      IDictionary<string, NitroxId> equippedItems, IDictionary<string, float> personalCompletedGoalsWithTimestamp, IDictionary<string, PingInstancePreference> pingInstancePreferences, IList<int> pinnedRecipePreferences, bool inPrecursor,
                      bool displaySurfaceWater)
        {
            PeerId = peerId;
            SessionId = sessionId;
            Name = name;
            IsPermaDeath = isPermaDeath;
            PlayerContext = playerContext;
            Position = position;
            Rotation = rotation;
            SubRootId = subRootId;
            GameObjectId = playerId;
            Permissions = perms;
            Stats = stats;
            GameMode = gameMode;
            LastStoredPosition = null;
            LastStoredSubRootID = Optional.Empty;
            UsedItems = new ThreadSafeList<NitroxTechType>(usedItems);
            QuickSlotsBindingIds = quickSlotsBindingIds;
            EquippedItems = new ThreadSafeDictionary<string, NitroxId>(equippedItems);
            visibleCells = new ThreadSafeSet<AbsoluteEntityCell>();
            PersonalCompletedGoalsWithTimestamp = new ThreadSafeDictionary<string, float>(personalCompletedGoalsWithTimestamp);
            PingInstancePreferences = new(pingInstancePreferences);
            PinnedRecipePreferences = new(pinnedRecipePreferences);
            InPrecursor = inPrecursor;
            DisplaySurfaceWater = displaySurfaceWater;
        }

        public static bool operator ==(Player? left, Player? right)
        {
            return Equals(left, right);
        }

        public static bool operator !=(Player? left, Player? right)
        {
            return !Equals(left, right);
        }

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(null, obj))
            {
                return false;
            }
            if (ReferenceEquals(this, obj))
            {
                return true;
            }
            if (obj.GetType() != GetType())
            {
                return false;
            }
            return Equals((Player)obj);
        }

        public override int GetHashCode()
        {
            return PeerId.GetHashCode();
        }

        public void AddCells(IEnumerable<AbsoluteEntityCell> cells)
        {
            foreach (AbsoluteEntityCell cell in cells)
            {
                if (visibleCells.Add(cell))
                {
                    ForgetMissingReports();
                }
            }
        }

        public void RemoveCells(IEnumerable<AbsoluteEntityCell> cells)
        {
            foreach (AbsoluteEntityCell cell in cells)
            {
                if (visibleCells.Remove(cell))
                {
                    ForgetMissingReports();
                }
            }
        }

        /// <summary>
        ///     How long a report that this player's client has no object for an entity (SimulationOwnershipRelease) counts, and how
        ///     long after the entity was sent to it again a new report is taken as its spawn failing again rather than a new loss.
        ///     A new loss after that is answered again; a client whose spawn keeps failing reports at most this often.
        /// </summary>
        public static readonly TimeSpan MISSING_REPORT_SPAN = TimeSpan.FromSeconds(5);

        public void RememberMissing(NitroxId id, DateTimeOffset now) => missingReportedAtById[id] = now;

        /// <summary>A player who just reported the entity missing would only hand it back.</summary>
        public bool ReportedMissingRecently(NitroxId id, DateTimeOffset now) =>
            missingReportedAtById.TryGetValue(id, out DateTimeOffset reportedAt) && now - reportedAt < MISSING_REPORT_SPAN;

        public void RememberSentAgain(NitroxId id, DateTimeOffset now) => sentAgainAtById[id] = now;

        public bool WasSentAgainRecently(NitroxId id, DateTimeOffset now) =>
            sentAgainAtById.TryGetValue(id, out DateTimeOffset sentAt) && now - sentAt < MISSING_REPORT_SPAN;

        /// <summary>The cells changed: what the client lacked may have come with them, or left with them.</summary>
        private void ForgetMissingReports()
        {
            missingReportedAtById.Clear();
            sentAgainAtById.Clear();
        }

        public bool HasCellLoaded(AbsoluteEntityCell cell)
        {
            return visibleCells.Contains(cell);
        }

        public void ClearVisibleCells()
        {
            visibleCells.Clear();
            ForgetMissingReports();
        }

        public bool CanSee(Entity entity)
        {
            if (entity is WorldEntity worldEntity)
            {
                return worldEntity is GlobalRootEntity || HasCellLoaded(worldEntity.AbsoluteEntityCell) ||
                       OutOfCellVisibleEntities.Contains(entity.Id);
            }

            return true;
        }

        /// <summary>
        ///     True if the player sees the entity now, or had loaded the cell it just left. A player who saw it leave has to
        ///     hear of the move: their game then puts it where it went (in a cell it does not have, which removes it) instead of
        ///     keeping it frozen at the edge of the cell, where a later destroy would never reach it.
        /// </summary>
        /// <param name="previousCell">The cell the entity left with this move, or null if it stayed in its cell.</param>
        public bool SeesMove(WorldEntity entity, AbsoluteEntityCell? previousCell)
        {
            return CanSee(entity) || (previousCell != null && HasCellLoaded(previousCell));
        }

        /// <summary>
        ///     Where the player is now. Inside a base or Cyclops the body is held by the sub, so a Cyclops that moved since
        ///     the player last walked has taken the player along; <see cref="Position" /> only changes when the player
        ///     moves.
        /// </summary>
        public NitroxVector3 CurrentPosition => Entity?.Transform is { Parent: not null } transform ? transform.Position : Position;

        public void Teleport(NitroxVector3 destination, Optional<NitroxId> subRootID, IPacketSender packetSender)
        {
            PlayerTeleported playerTeleported = new(Name, Position, destination, subRootID);

            // "back" returns to where the player was, so it needs the sub the player was in, not the one of the destination
            LastStoredPosition = playerTeleported.DestinationFrom;
            LastStoredSubRootID = SubRootId;
            Position = playerTeleported.DestinationTo;
            packetSender.SendPacketAsync(playerTeleported, SessionId);
        }

        public override string ToString()
        {
            return $"[{nameof(Player)} - {nameof(PeerId)}: {PeerId}, {nameof(Name)}: {Name}, Perms: {Permissions}, {nameof(Position)}: {Position}]";
        }

        /// <summary>
        ///     Returns a <b>new</b> list from the original set. To use the original set, use <see cref="AddCells" />,
        ///     <see cref="RemoveCells" /> and <see cref="HasCellLoaded" />.
        /// </summary>
        internal List<AbsoluteEntityCell> GetVisibleCells()
        {
            return [.. visibleCells];
        }

        private bool Equals(Player other)
        {
            return PeerId == other.PeerId;
        }
    }
}

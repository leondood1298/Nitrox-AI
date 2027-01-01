using System.Collections.Concurrent;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.GameLogic.PlayerAnimation;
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

        public string? IdentityPublicKey { get; set; }

        /// <summary>
        ///     Only then is <see cref="GrantedPermissions" /> trusted (see <see cref="GameLogic.PlayerRanks" />).
        /// </summary>
        public bool IdentityVerifiedThisSession { get; set; }

        public Perms? GrantedPermissions { get; set; }

        public bool IsMuted { get; set; }

        public bool IsPermaDeath { get; set; }
        public NitroxVector3 Position { get; set; }
        public NitroxQuaternion Rotation { get; set; }
        public NitroxId GameObjectId { get; set; }
        public Optional<NitroxId> SubRootId { get; set; }
        public Perms Permissions { get; set; }
        public PlayerStatsData Stats { get; set; }
        public SubnauticaGameMode GameMode { get; set; }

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
        public ThreadSafeSet<PdaNotification> UnreadPdaNotifications { get; set; } = [];
        public bool HasFinishedInitialSync { get; set; }

        // Only announced when they change, so PlayerSyncFinishedProcessor tells them to a player who joins
        public PlayerHeldItemChanged? HeldItem { get; set; }
        public BenchChanged? Bench { get; set; }
        public BedEnterAnimation? Bed { get; set; }
        public ThreadSafeDictionary<AnimChangeType, AnimationChangeEvent> LastingAnimations { get; } = [];

        public NitroxVector3? LastSurroundingsCheckPosition { get; set; }

        /// <summary>
        ///     Until then <see cref="Position" /> is the world's origin, which is a real place others can be near.
        /// </summary>
        public bool HasReportedPosition { get; set; }

        public GameLogic.Entities.ReportedVehicleSurroundings ReportedVehicleSurroundings { get; } = new();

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
        ///     How long a client's report that it has no object for an entity counts, and how long after a resend a new report is taken as the spawn failing again.
        /// </summary>
        public static readonly TimeSpan MISSING_REPORT_SPAN = TimeSpan.FromSeconds(5);

        public void RememberMissing(NitroxId id, DateTimeOffset now) => missingReportedAtById[id] = now;

        public bool ReportedMissingRecently(NitroxId id, DateTimeOffset now) =>
            missingReportedAtById.TryGetValue(id, out DateTimeOffset reportedAt) && now - reportedAt < MISSING_REPORT_SPAN;

        public void RememberSentAgain(NitroxId id, DateTimeOffset now) => sentAgainAtById[id] = now;

        public bool WasSentAgainRecently(NitroxId id, DateTimeOffset now) =>
            sentAgainAtById.TryGetValue(id, out DateTimeOffset sentAt) && now - sentAt < MISSING_REPORT_SPAN;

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
        ///     A player who saw the entity leave its cell has to hear of the move, or it stays frozen at the cell's edge.
        /// </summary>
        public bool SeesMove(WorldEntity entity, AbsoluteEntityCell? previousCell)
        {
            return CanSee(entity) || (previousCell != null && HasCellLoaded(previousCell));
        }

        /// <summary>
        ///     Inside a moving Cyclops this differs from <see cref="Position" />, which only changes when the player moves.
        /// </summary>
        public NitroxVector3 CurrentPosition => Entity?.Transform is { Parent: not null } transform ? transform.Position : Position;

        public void Teleport(NitroxVector3 destination, Optional<NitroxId> subRootID, IPacketSender packetSender)
        {
            PlayerTeleported playerTeleported = new(Name, Position, destination, subRootID);

            // "back" needs the sub the player was in, not the one of the destination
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

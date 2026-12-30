using System.Collections.Generic;
using System.Linq;
using System.Net;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Players;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.Resources.Parsers;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// TODO: Refactor this to a QueuingBackgroundService to simplify state tracking.
internal sealed class JoiningManager(
    IPacketSender packetSender,
    PlayerManager playerManager,
    SessionManager sessionManager,
    WorldEntityManager worldEntityManager,
    PdaManager pdaManager,
    ResourceTrackerManager resourceTrackerManager,
    StoryManager storyManager,
    StoryScheduler storyScheduler,
    EntitySimulation entitySimulation,
    EscapePodManager escapePodManager,
    EntityRegistry entityRegistry,
    LootSpawnerResource lootSpawnerResource,
    SessionSettings sessionSettings,
    ActiveTeleporters activeTeleporters,
    CollectedTimeCapsules collectedTimeCapsules,
    IOptions<SubnauticaServerOptions> options,
    ILogger<JoiningManager> logger)
    : ISessionCleaner
{
    private static readonly TimeSpan SYNC_POLL_PERIOD = TimeSpan.FromMilliseconds(100);

    private readonly IPacketSender packetSender = packetSender;
    private readonly PlayerManager playerManager = playerManager;
    private readonly SessionManager sessionManager = sessionManager;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly PdaManager pdaManager = pdaManager;
    private readonly ResourceTrackerManager resourceTrackerManager = resourceTrackerManager;
    private readonly StoryManager storyManager = storyManager;
    private readonly StoryScheduler storyScheduler = storyScheduler;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly IOptions<SubnauticaServerOptions> options = options;
    private readonly ILogger<JoiningManager> logger = logger;
    private readonly EscapePodManager escapePodManager = escapePodManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly LootSpawnerResource lootSpawnerResource = lootSpawnerResource;
    private readonly SessionSettings sessionSettings = sessionSettings;
    private readonly ActiveTeleporters activeTeleporters = activeTeleporters;
    private readonly CollectedTimeCapsules collectedTimeCapsules = collectedTimeCapsules;

    private readonly ThreadSafeQueue<SessionId> joinQueue = new();
    private readonly Lock queueLocker = new(); // Necessary to avoid race conditions between JoinQueueLoop and AddToJoinQueue
    private bool queueActive;
    private readonly Lock syncLocker = new();
    private SessionId? syncingSession;
    private TaskCompletionSource? syncFinished;

    internal enum SyncOutcome
    {
        FINISHED,
        DISCONNECTED,
        TIMED_OUT,
        FAILED
    }

    internal const string SYNC_FAILED_REASON = "The server could not send you the world. Its log has the details; try joining again.";

    /// <summary>
    ///     Kicks the player if sending fails; otherwise they would wait on the loading screen forever.
    /// </summary>
    private async Task<bool> TrySendInitialSyncAsync(SessionId sessionId, string name)
    {
        try
        {
            await SendInitialSyncAsync(sessionId);
            return true;
        }
        catch (Exception ex)
        {
            logger.ZLogError(ex, $"Could not send the world to {name}; they are disconnected");
            // The kicked client disconnects itself (UserKickedProcessor), which cleans up the session
            await packetSender.SendPacketAsync(new PlayerKicked(SYNC_FAILED_REASON), sessionId);
            return false;
        }
    }

    internal static async Task<SyncOutcome> WaitForSyncAsync(Task finished, Func<bool> isConnected, TimeSpan timeout, TimeSpan pollPeriod, TimeProvider? timeProvider = null)
    {
        timeProvider ??= TimeProvider.System;
        long start = timeProvider.GetTimestamp();
        while (true)
        {
            if (finished.IsCompleted)
            {
                return SyncOutcome.FINISHED;
            }
            if (!isConnected())
            {
                return SyncOutcome.DISCONNECTED;
            }
            if (timeProvider.GetElapsedTime(start) >= timeout)
            {
                return SyncOutcome.TIMED_OUT;
            }
            // Never with a cancelled token: that throws out of the loop, so a player who timed out would never be kicked
            await Task.WhenAny(finished, Task.Delay(pollPeriod, timeProvider));
        }
    }

    /// <summary>
    ///     A player whose sync had already timed out is announced to the others here, as nothing else would announce it.
    /// </summary>
    /// <returns>True if the player is the one the queue waits for.</returns>
    public async Task<bool> SyncFinishedAsync(Player player)
    {
        lock (syncLocker)
        {
            if (syncingSession == player.SessionId && syncFinished != null)
            {
                syncFinished.TrySetResult();
                return true;
            }
        }
        logger.ZLogWarning($"{player.Name} finished loading after the join queue stopped waiting for them");
        await BroadcastPlayerJoinedAsync(player);
        return false;
    }

    private async Task JoinQueueLoop()
    {
        while (true)
        {
            lock (queueLocker)
            {
                if (joinQueue.Count == 0)
                {
                    queueActive = false;
                    return;
                }
            }

            try
            {
                SessionId sessionId = joinQueue.Dequeue();
                string? name = playerManager.GetPlayerReservation(sessionId)?.PlayerName;
                if (name == null)
                {
                    continue;
                }

                // Do this after dequeuing because everyone's position shifts forward
                SessionId[] array = [.. joinQueue];
                for (int i = 0; i < array.Length; i++)
                {
                    SessionId s = array[i];
                    await packetSender.SendPacketAsync(new JoinQueueInfo(i + 1, options.Value.InitialSyncTimeout), s);
                }

                logger.ZLogInformation($"Starting sync for player {name}");
                TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (syncLocker)
                {
                    syncingSession = sessionId;
                    syncFinished = finished;
                }
                SyncOutcome outcome;
                try
                {
                    if (await TrySendInitialSyncAsync(sessionId, name))
                    {
                        outcome = await WaitForSyncAsync(finished.Task, () => sessionManager.IsConnected(sessionId), TimeSpan.FromMilliseconds(options.Value.InitialSyncTimeout), SYNC_POLL_PERIOD);
                    }
                    else
                    {
                        outcome = SyncOutcome.FAILED;
                    }
                }
                finally
                {
                    lock (syncLocker)
                    {
                        syncingSession = null;
                        syncFinished = null;
                    }
                }

                switch (outcome)
                {
                    case SyncOutcome.FAILED:
                        // Told and kicked in TrySendInitialSyncAsync
                        break;
                    case SyncOutcome.DISCONNECTED:
                        logger.ZLogInformation($"Player {name} disconnected while syncing");
                        break;
                    case SyncOutcome.TIMED_OUT:
                        logger.ZLogInformation($"Initial sync timed out for player {name}");
                        await packetSender.SendPacketAsync(new PlayerKicked("Initial sync took too long and timed out"), sessionId);
                        break;
                    default:
                        logger.ZLogInformation($"Player {name} joined successfully. Remaining requests: {joinQueue.Count}");
                        if (!playerManager.TryGetPlayerBySessionId(sessionId, out Player? player))
                        {
                            throw new Exception($"Failed to get player object for session #{sessionId}");
                        }
                        await BroadcastPlayerJoinedAsync(player);
                        break;
                }
            }
            catch (Exception e)
            {
                logger.ZLogInformation($"Unexpected error during player connection inside the join queue: {e}");
            }
        }
    }

    public void AddToJoinQueue(SessionId sessionId)
    {
        // Necessary to avoid race conditions between JoinQueueLoop and AddToJoinQueue
        lock (queueLocker)
        {
            logger.ZLogInformation($"Added player {playerManager.GetPlayerReservation(sessionId)?.PlayerName} to queue");
            joinQueue.Enqueue(sessionId);

            if (queueActive)
            {
                packetSender.SendPacketAsync(new JoinQueueInfo(joinQueue.Count, options.Value.InitialSyncTimeout), sessionId);
            }
            else
            {
                // It may be possible to use the task's status itself for this,
                // but the ContinueWithHandleError callback might cause issues
                queueActive = true;
                Task.Run(JoinQueueLoop).ContinueWithHandleError();
            }
        }
    }

    private async Task SendInitialSyncAsync(SessionId sessionId)
    {
        Player player = playerManager.CreatePlayerData(sessionId, out bool wasBrandNewPlayer);
        (NitroxId assignedEscapePodId, EscapePodEntity? newlyCreatedEscapePod) = await escapePodManager.AssignPlayerToEscapePodAsync(player.PeerId);

        if (wasBrandNewPlayer)
        {
            player.SubRootId = assignedEscapePodId;
        }

        if (newlyCreatedEscapePod is { } validEscapePod)
        {
            worldEntityManager.TrackEntityInTheWorld(validEscapePod);
            SpawnEntities spawnNewEscapePod = new(validEscapePod);
            foreach (Player otherPlayer in playerManager.GetConnectedPlayersExcept(sessionId))
            {
                // Players still queued haven't received InitialPlayerSync yet, so they'll get the pod (with their PlayerEntity) there
                if (otherPlayer.Entity != null)
                {
                    await packetSender.SendPacketAsync(spawnNewEscapePod, otherPlayer.SessionId);
                }
            }
        }

        IPAddress? address = sessionManager.GetEndPoint(sessionId)?.Address;
        player.Permissions = PlayerRanks.OnJoin(player, options.Value.DefaultPlayerPerm, options.Value.LocalhostIsAdmin, address);
        if (options.Value.LocalhostIsAdmin && PlayerRanks.IsLoopback(address))
        {
            logger.ZLogInformation($"'{player.Name}' joined from this computer (localhost) and is {player.Permissions}");
        }

        List<SimulatedEntity> simulations = entitySimulation.AssignGlobalRootEntitiesAndGetData(player);

        player.Entity = wasBrandNewPlayer ? await SetupNewPlayerEntityAsync(player) : await RespawnExistingEntityAsync(player);
        RebuildBodyEquipment(player);

        // A Cyclops moves on after a player aboard stops sending, or quits; their place relative to it is still true
        if (player.Entity.Transform.Parent != null && player.SubRootId.HasValue && entityRegistry.TryGetEntityById(player.SubRootId.Value, out VehicleEntity _))
        {
            player.Position = player.Entity.Transform.Position;
            player.Rotation = player.Entity.Transform.Rotation;
        }
        // Their Cyclops or base was destroyed while they were away: no position makes the client use the Lifepod's spawn point
        else if (player.SubRootId.HasValue && !entityRegistry.TryGetEntityById(player.SubRootId.Value, out Entity _))
        {
            logger.ZLogInformation($"{player.Name} was in {player.SubRootId.Value}, which is gone; they come back in their Lifepod");
            player.SubRootId = assignedEscapePodId;
            player.Position = NitroxVector3.Zero;
            // Other clients drop a body whose parent they cannot find
            entityRegistry.ReparentEntity(player.Entity, assignedEscapePodId);
        }

        // Copied: the packet is serialized here while packet processors keep changing the live entities
        List<GlobalRootEntity> liveGlobalRootEntities = worldEntityManager.GetGlobalRootEntities(true);
        // Not from the copies, which don't have them
        Dictionary<NitroxId, int> buildOperations = BuildingManager.GetEntitiesOperations(liveGlobalRootEntities);
        List<GlobalRootEntity> globalRootEntities = EntityCopies.Copy(liveGlobalRootEntities, out bool torn);
        if (torn)
        {
            logger.ZLogWarning($"The world kept changing while it was copied for {player.Name}; a few items may show only after a resync");
        }
        bool isFirstPlayer = playerManager.GetConnectedPlayers().Count == 1;

        // The infection is the world's, not the player's: stages and the cure that happened while they were away count
        SubnauticaServerOptions serverOptions = options.Value;
        player.Stats = storyManager.WithSharedInfection(player.Stats ?? new PlayerStatsData(serverOptions.DefaultOxygenValue, serverOptions.DefaultMaxOxygenValue, serverOptions.DefaultHealthValue,
                                                                                            serverOptions.DefaultHungerValue, serverOptions.DefaultThirstValue, serverOptions.DefaultInfectionValue));

        // Other players' pings are keyed by their entity
        PingPreferenceAuthority.RemoveGone(player.PingInstancePreferences,
                                           id => entityRegistry.TryGetEntityById(id, out Entity _) || playerManager.GetAllPlayers().Any(other => other.GameObjectId == id));

        InitialPlayerSync initialPlayerSync = new(
            player.GameObjectId,
            wasBrandNewPlayer,
            assignedEscapePodId,
            player.EquippedItems,
            player.UsedItems,
            player.QuickSlotsBindingIds,
            pdaManager.GetInitialPDAData(),
            storyManager.GetInitialStoryGoalData(storyScheduler, player),
            player.Position,
            player.Rotation,
            player.SubRootId,
            player.Stats,
            GetOtherPlayers(player),
            globalRootEntities,
            simulations,
            player.GameMode,
            player.Permissions,
            wasBrandNewPlayer ? IntroCinematicMode.LOADING : IntroCinematicMode.COMPLETED,
            new(new(player.PingInstancePreferences), player.PinnedRecipePreferences.ToList()),
            storyManager.GetTimeData(),
            isFirstPlayer,
            buildOperations,
            options.Value.KeepInventoryOnDeath,
            sessionSettings,
            player.InPrecursor,
            player.DisplaySurfaceWater,
            options.Value.MarkDeathPointsWithBeacon,
            activeTeleporters.GetAll(),
            player.UnreadPdaNotifications.ToList(),
            collectedTimeCapsules.GetAll(),
            player.DeathMarkers.ToList(),
            resourceTrackerManager.GetResources()
        );

        await packetSender.SendPacketAsync(initialPlayerSync, player.SessionId);

        IEnumerable<PlayerContext> GetOtherPlayers(Player player)
        {
            return playerManager.GetConnectedPlayers().Where(p => p != player).Select(p => p.PlayerContext);
        }

        async Task<PlayerEntity> SetupNewPlayerEntityAsync(Player player)
        {
            NitroxTransform transform = new(player.Position, player.Rotation, NitroxVector3.One);
            List<Entity> startingItems = [];
            foreach (NitroxTechType techType in await lootSpawnerResource.GetEscapePodTechTypesAsync())
            {
                startingItems.Add(new InventoryItemEntity(new(), null, techType, null, player.GameObjectId, []));
            }

            PlayerEntity playerEntity = new(transform, 0, null, false, player.GameObjectId, NitroxTechType.None, null, player.SubRootId.OrNull(), startingItems);
            entityRegistry.AddOrUpdate(playerEntity);
            worldEntityManager.TrackEntityInTheWorld(playerEntity);
            return playerEntity;
        }

        async Task<PlayerEntity> RespawnExistingEntityAsync(Player player)
        {
            if (entityRegistry.TryGetEntityById(player.PlayerContext.PlayerNitroxId, out PlayerEntity playerWorldEntity))
            {
                return playerWorldEntity;
            }
            logger.ZLogError($"Unable to find player entity for {player.Name}. Re-creating one");
            return await SetupNewPlayerEntityAsync(player);
        }
    }

    /// <summary>
    ///     Rebuilds the body's equipment, which the other clients show, from the items the server holds as the player's equipped ones.
    /// </summary>
    private void RebuildBodyEquipment(Player player)
    {
        PlayerMetadata equipment = PlayerMetadataAuthority.FromEquippedItems(player.EquippedItems.ToList(),
                                                                             id => entityRegistry.TryGetEntityById(id, out Entity? item) ? item.TechType : null,
                                                                             out List<string> unknownSlots);
        if (unknownSlots.Count > 0)
        {
            logger.ZLogWarning($"The equipped items of {player.Name} in slots [{string.Join(", ", unknownSlots)}] are not in the world; their body shows them as empty");
        }
        if (player.Entity.Metadata is not PlayerMetadata stored || !SameEquipment(stored, equipment))
        {
            logger.ZLogInformation($"Rebuilt the body equipment of {player.Name} from their equipped items: {player.Entity.Metadata?.ToString() ?? "none"} -> {equipment}");
        }
        player.Entity.Metadata = equipment;

        static bool SameEquipment(PlayerMetadata a, PlayerMetadata b) =>
            (a.EquippedItems ?? []).Select(item => (item.Slot, item.Id)).OrderBy(pair => pair.Slot).SequenceEqual(b.EquippedItems.Select(item => (item.Slot, item.Id)).OrderBy(pair => pair.Slot));
    }

    private async Task BroadcastPlayerJoinedAsync(Player player)
    {
        PlayerJoinedMultiplayerSession playerJoinedPacket = new(player.PlayerContext, player.Entity);
        await packetSender.SendPacketToOthersAsync(playerJoinedPacket, player.SessionId);
    }

    public Task OnEventAsync(ISessionCleaner.Args args)
    {
        // They may have been queued, so just erase their entry
        joinQueue.RemoveWhere(sessionId => Equals(sessionId, args.Session.Id));
        return Task.CompletedTask;
    }
}

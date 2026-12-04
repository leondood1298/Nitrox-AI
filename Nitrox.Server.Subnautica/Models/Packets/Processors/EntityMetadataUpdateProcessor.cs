using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntityMetadataUpdateProcessor(PlayerManager playerManager, EntityRegistry entityRegistry, SimulationOwnershipData simulationOwnershipData, ScannerRoomManager scannerRoomManager, BasePowerManager basePowerManager,
    WorldEntityManager worldEntityManager, EntitySimulation entitySimulation, ItemClaims itemClaims, ILogger<EntityMetadataUpdateProcessor> logger, MetadataWriteCrossings? writeCrossings = null) : IAuthPacketProcessor<EntityMetadataUpdate>
{
    private readonly MetadataWriteCrossings writeCrossings = writeCrossings ?? new MetadataWriteCrossings();
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;
    private readonly BasePowerManager basePowerManager = basePowerManager;
    private readonly ItemClaims itemClaims = itemClaims;
    private readonly ILogger<EntityMetadataUpdateProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, EntityMetadataUpdate packet)
    {
        if (!entityRegistry.TryGetEntityById(packet.Id, out Entity entity))
        {
            if (packet.NewValue is PowerSourceMetadata)
            {
                // Sent up to once a second; the base power diagnostics thin out the repeats
                basePowerManager.RejectUnknownSource(context.Sender, packet.Id);
                return;
            }
            if (packet.NewValue is MapRoomCameraMetadata)
            {
                // A camera's battery can be reported once more while its removal is on its way
                scannerRoomManager.RejectMetadataForUnknownCamera(context.Sender, packet.Id);
                return;
            }
            logger.ZLogError($"Entity metadata {packet.NewValue.GetType()} updated on an entity unknown to the server {packet.Id}");
            return;
        }

        if (packet.NewValue is CyclopsMetadata requestedCyclops)
        {
            await ProcessCyclopsMetadataAsync(context, entity, requestedCyclops);
            return;
        }

        if ((GateEscapePodMetadata(context.Sender, entity, packet.NewValue) ??
             GatePlayerMetadata(context.Sender, entity, packet.NewValue) ??
             GatePowerMetadata(context.Sender, entity, packet.NewValue) ??
             GateScannerRoomMetadata(context.Sender, entity, packet.NewValue) ??
             GateCreatureMetadata(context.Sender, entity, packet.NewValue) ??
             GateFiltrationMachineMetadata(context.Sender, entity, packet.NewValue) ??
             GateTimeCapsuleMetadata(context.Sender, entity, packet.NewValue) ??
             GatePictureFrameMetadata(context.Sender, entity, packet.NewValue) ??
             GateDrillableMetadata(context.Sender, entity, packet.NewValue) ??
             GatePlantMetadata(context.Sender, entity, packet.NewValue) ??
             GateCrafterMetadata(context.Sender, entity, packet.NewValue)) is { } result)
        {
            await SendResultAsync(context, entity, result);
            return;
        }

        // A laser cut only grows and stays open once open (SealedCutAuthority)
        EntityMetadata acceptedMetadata = SealedCutAuthority.Merge(entity.Metadata, packet.NewValue);
        if (TryProcessMetadata(context.Sender, entity, ref acceptedMetadata))
        {
            entity.Metadata = acceptedMetadata;
            // A sender whose change crossed another player's gets the kept one back (see MetadataWriteCrossings)
            bool crossed = writeCrossings.Kept(packet.Id, context.Sender.SessionId);
            await SendUpdateToVisiblePlayersAsync(context, new EntityMetadataUpdate(packet.Id, acceptedMetadata), entity, crossed);
        }
    }

    /// <summary>
    ///     A pod's repair state is its only metadata; another kind would bring the pod back broken after a rejoin or restart.
    /// </summary>
    private MetadataUpdateResult? GateEscapePodMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (entity is not EscapePodEntity || metadata is EscapePodMetadata)
        {
            return null;
        }
        logger.ZLogWarning($"Player {sender.Name} tried replacing the repair state of escape pod {entity.Id} with {metadata.GetType().Name}");
        return MetadataUpdateResult.Reject;
    }

    private MetadataUpdateResult? GatePlayerMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        PlayerMetadata? equipment = metadata as PlayerMetadata;
        switch (PlayerMetadataAuthority.Judge(entity is PlayerEntity, equipment != null, sender.GameObjectId == entity.Id, sender.HasFinishedInitialSync))
        {
            case PlayerMetadataVerdict.NOT_PLAYER_STATE:
                return null;
            case PlayerMetadataVerdict.ACCEPT:
                sender.EquippedItems.Clear();
                foreach (PlayerMetadata.EquippedItem item in equipment!.EquippedItems)
                {
                    sender.EquippedItems[item.Slot] = item.Id;
                }
                entity.Metadata = equipment;
                return MetadataUpdateResult.Accept(equipment);
            case PlayerMetadataVerdict.NOT_JOINED_YET:
                logger.ZLogInformation($"Ignored the equipment of {sender.Name} sent before their join finished: [{string.Join(", ", equipment!.EquippedItems.Select(item => item.Slot))}]");
                return MetadataUpdateResult.Reject;
            case PlayerMetadataVerdict.OTHER_PLAYERS_BODY:
                logger.ZLogWarningOnce($"Player {sender.Name} tried updating the equipment of another player's body {entity.Id}");
                return MetadataUpdateResult.Reject;
            case PlayerMetadataVerdict.NOT_ON_A_PLAYER:
                logger.ZLogWarningOnce($"Player {sender.Name} sent an equipment list for {entity.GetType().Name} {entity.Id}, which is no player");
                return MetadataUpdateResult.Reject;
            default:
                // A damage or heal report of the body's lungs: harmless once it is not stored
                return MetadataUpdateResult.Reject;
        }
    }

    private MetadataUpdateResult? GatePowerMetadata(Player sender, Entity entity, EntityMetadata metadata) => metadata switch
    {
        PowerSourceMetadata powerState => basePowerManager.AcceptState(sender, entity, powerState),
        ThermalPlantMetadata temperatureReport => basePowerManager.AcceptTemperature(entity, temperatureReport),
        // A Lifepod cell holds nothing but its power state, also before its first report
        _ when entity.Metadata is PowerSourceMetadata || entity is EscapePodPowerCellEntity => basePowerManager.RejectReplacement(sender, entity, metadata),
        _ => null
    };

    private MetadataUpdateResult? GateScannerRoomMetadata(Player sender, Entity entity, EntityMetadata metadata) => metadata switch
    {
        MapRoomMetadata scanState => scannerRoomManager.AcceptRoomMetadata(sender, entity, scanState),
        MapRoomCameraMetadata cameraState => scannerRoomManager.TryAcceptCameraMetadata(sender, entity, cameraState),
        CrafterMetadata when entity is MapRoomEntity room => scannerRoomManager.RejectFabricatorStateForRoom(sender, room),
        _ when ScannerRoomManager.HoldsScannerRoomState(entity) => scannerRoomManager.RejectReplacement(sender, entity, metadata),
        _ => null
    };

    /// <summary>
    ///     An infection is merged into the creature's metadata (see <see cref="CreatureMetadataAuthority" />) but relayed as it was sent.
    /// </summary>
    private MetadataUpdateResult? GateCreatureMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (metadata is not CreatureMetadata requested)
        {
            return null;
        }
        if (requested is CreatureInfectionMetadata && !CreatureMetadataAuthority.IsFromSimulatingPlayer(simulationOwnershipData.GetPlayerForLock(entity.Id), sender))
        {
            return MetadataUpdateResult.Reject;
        }
        bool bringsOtherSize = CreatureMetadataAuthority.BringsOtherSize(entity.Metadata, requested);
        if (CreatureMetadataAuthority.Merge(entity.Metadata, requested) is not { } accepted)
        {
            return MetadataUpdateResult.Reject;
        }
        entity.Metadata = accepted;
        if (bringsOtherSize)
        {
            // The sender too gets the kept size, as it shows its own roll
            requested.WithSize(accepted.Size);
            return MetadataUpdateResult.AcceptAndEcho(requested);
        }
        // Other creature metadata is sent as merged (a Sea Emperor baby's drops only add up)
        return MetadataUpdateResult.Accept(requested is CreatureInfectionMetadata ? requested : accepted);
    }

    /// <summary>
    ///     The timers come from the simulating player (see <see cref="FiltrationMachineMetadataAuthority" />) and are the
    ///     machine's only metadata: another kind would reset the machine after a rejoin or restart.
    /// </summary>
    private MetadataUpdateResult? GateFiltrationMachineMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (metadata is FiltrationMachineMetadata requested)
        {
            bool fromSimulatingPlayer = simulationOwnershipData.GetPlayerForLock(entity.Id) == sender;
            if (!FiltrationMachineMetadataAuthority.TryAccept(entity, requested, fromSimulatingPlayer, out FiltrationMachineMetadata? accepted))
            {
                return MetadataUpdateResult.Reject;
            }
            entity.Metadata = accepted;
            return MetadataUpdateResult.Accept(accepted);
        }
        if (entity.Metadata is FiltrationMachineMetadata)
        {
            logger.ZLogWarning($"Player {sender.Name} tried replacing the timers of filtration machine {entity.Id} with {metadata.GetType().Name}");
            return MetadataUpdateResult.Reject;
        }
        return null;
    }

    /// <summary>
    ///     Every client asks the game's online service with its own account about a time capsule. The first answer is kept for everybody.
    /// </summary>
    private MetadataUpdateResult? GateTimeCapsuleMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (metadata is not TimeCapsuleMetadata answer)
        {
            return null;
        }
        switch (entity.Metadata)
        {
            case null:
                entity.Metadata = answer;
                return MetadataUpdateResult.Accept(answer);
            case TimeCapsuleMetadata kept:
                return MetadataUpdateResult.RejectAndCorrect(kept);
            default:
                logger.ZLogWarningOnce($"Player {sender.Name} tried replacing the {entity.Metadata.GetType().Name} of {entity.Id} with a time capsule");
                return MetadataUpdateResult.Reject;
        }
    }

    /// <summary>
    ///     A frame's picture is set only by <see cref="PictureFrameUploadProcessor" />: an update could name a picture the world does not hold.
    /// </summary>
    private MetadataUpdateResult? GatePictureFrameMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (metadata is not PictureFrameMetadata && entity.Metadata is not PictureFrameMetadata)
        {
            return null;
        }
        logger.ZLogWarningOnce($"Player {sender.Name} tried setting the picture of {entity.Id} with {metadata.GetType().Name}");
        return MetadataUpdateResult.Reject;
    }

    private MetadataUpdateResult? GateDrillableMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (metadata is not DrillableMetadata requested)
        {
            return null;
        }
        // Only the ion cube deposit of the Primary Containment Facility is restored by the game; it is a child of the facility
        if (DrillableMetadataAuthority.Merge(entity.Metadata as DrillableMetadata, requested, entity is PathBasedChildEntity) is not { } accepted)
        {
            logger.ZLogWarningOnce($"Player {sender.Name} sent drilling state with another number of chunks for {entity.Id}");
            return MetadataUpdateResult.Reject;
        }
        entity.Metadata = accepted;
        return DrillableMetadataAuthority.SenderIsBehind(requested, accepted) ? MetadataUpdateResult.AcceptAndEcho(accepted) : MetadataUpdateResult.Accept(accepted);
    }

    /// <summary>
    ///     Merged per fruit (see <see cref="PlantMetadataAuthority" />): anyone may pick, only the player who decides the plant grows fruit back.
    /// </summary>
    private MetadataUpdateResult? GatePlantMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        switch (metadata)
        {
            // A wild plant (Creepvine, blood root, ...) holds its fruit itself; nobody grows them back
            case FruitPlantMetadata requested:
            {
                FruitPlantMetadata? stored = entity.Metadata as FruitPlantMetadata;
                Player? decider = simulationOwnershipData.GetPlayerForLock(entity.Id);
                bool senderDecides = decider == sender;
                FruitPlantMetadata? accepted = PlantMetadataAuthority.MergeFruit(stored, requested, senderDecides, index => itemClaims.PickedLately(entity.Id, index));
                if (accepted == null)
                {
                    LogFruitReport(sender, entity.Id, entity.Id, decider, stored, requested, null, false);
                    return MetadataUpdateResult.Reject;
                }
                NotePicks(entity.Id, stored, accepted);
                entity.Metadata = accepted;
                bool echo = PlantMetadataAuthority.SenderIsBehind(requested, accepted);
                LogFruitReport(sender, entity.Id, entity.Id, decider, stored, requested, accepted, echo);
                return echo ? MetadataUpdateResult.AcceptAndEcho(accepted) : MetadataUpdateResult.Accept(accepted);
            }
            case PlantableMetadata requested:
            {
                PlantableMetadata? stored = entity.Metadata as PlantableMetadata;
                NitroxId? deciderId = FindPlantDecider(entity);
                Player? decider = deciderId != null ? simulationOwnershipData.GetPlayerForLock(deciderId) : null;
                bool senderDecides = decider != null && decider == sender;
                PlantableMetadata? accepted = PlantMetadataAuthority.MergePlantable(stored, requested, senderDecides, index => itemClaims.PickedLately(entity.Id, index));
                if (accepted == null)
                {
                    LogFruitReport(sender, entity.Id, deciderId, decider, stored?.FruitPlantMetadata, requested.FruitPlantMetadata, null, false);
                    return MetadataUpdateResult.Reject;
                }
                NotePicks(entity.Id, stored?.FruitPlantMetadata, accepted.FruitPlantMetadata);
                entity.Metadata = accepted;
                bool echo = stored != null && PlantMetadataAuthority.SenderIsBehind(requested, accepted);
                LogFruitReport(sender, entity.Id, deciderId, decider, stored?.FruitPlantMetadata, requested.FruitPlantMetadata, accepted.FruitPlantMetadata, echo);
                return echo ? MetadataUpdateResult.AcceptAndEcho(accepted) : MetadataUpdateResult.Accept(accepted);
            }
            default:
                return null;
        }
    }

    private void LogFruitReport(Player sender, NitroxId plantId, NitroxId? deciderId, Player? decider, FruitPlantMetadata? stored, FruitPlantMetadata? requested, FruitPlantMetadata? accepted, bool echo)
    {
        if (requested == null && stored == null)
        {
            return;
        }
        string deciderText = deciderId == null ? "-" : $"{deciderId.ToString()[..8]}:{decider?.Name ?? "-"}";
        if (accepted == null)
        {
            logger.ZLogWarning($"[PLD1] plant={plantId} from={sender.Name} decider={deciderText} out=reject reason=fruit_count stored={PlantMetadataAuthority.Describe(stored)} sent={PlantMetadataAuthority.Describe(requested)}");
            return;
        }
        string refused = string.Join(",", PlantMetadataAuthority.RefusedGrowths(requested, accepted));
        string line = $"[PLD1] plant={plantId} from={sender.Name} decides={decider == sender} decider={deciderText} stored={PlantMetadataAuthority.Describe(stored)} sent={PlantMetadataAuthority.Describe(requested)} kept={PlantMetadataAuthority.Describe(accepted)} refused=[{refused}] echo={echo}";
        if (refused.Length > 0)
        {
            logger.ZLogWarning($"{line}");
        }
        else
        {
            logger.ZLogInformation($"{line}");
        }
    }

    private void NotePicks(NitroxId plantId, FruitPlantMetadata? stored, FruitPlantMetadata? accepted)
    {
        foreach (int index in PlantMetadataAuthority.NewlyPicked(stored, accepted))
        {
            itemClaims.NotePicked(plantId, index);
        }
    }

    /// <summary>
    ///     The entity whose simulating player decides a planted plant, as the clients decide it (PlanterExtensions): the
    ///     containment of a containment's planter, else the base or Cyclops the planter is in, else the outdoor planter.
    /// </summary>
    private NitroxId? FindPlantDecider(Entity plant)
    {
        NitroxId? planterId = plant.ParentId;
        NitroxId? baseOrCyclopsId = null;
        HashSet<NitroxId> visited = [plant.Id];
        NitroxId? parentId = plant.ParentId;
        while (parentId != null && visited.Add(parentId) && entityRegistry.TryGetEntityById(parentId, out Entity? parent))
        {
            switch (parent)
            {
                case InteriorPieceEntity { IsWaterPark: true }:
                    return parent.Id;
                case BuildEntity or VehicleEntity when baseOrCyclopsId == null:
                    baseOrCyclopsId = parent.Id;
                    break;
            }
            parentId = parent.ParentId;
        }
        return baseOrCyclopsId ?? planterId;
    }

    /// <summary>
    ///     A Cyclops' helm controls belong to its pilot, its hull to its simulating player (see <see cref="CyclopsMetadataAuthority" />).
    ///     When the Cyclops is destroyed, the vehicles docked in it go with it, as in the game.
    /// </summary>
    private async Task ProcessCyclopsMetadataAsync(AuthProcessorContext context, Entity cyclops, CyclopsMetadata requested)
    {
        if (cyclops is not VehicleEntity)
        {
            logger.ZLogWarningOnce($"Player {context.Sender.Name} tried applying Cyclops metadata to {cyclops.GetType().Name} {cyclops.Id}");
            return;
        }

        CyclopsMetadata? stored = cyclops.Metadata as CyclopsMetadata;
        Player? simulator = simulationOwnershipData.GetPlayerForLock(cyclops.Id);
        bool senderSimulates = simulator == null || simulator == context.Sender;
        Player? pilot = playerManager.GetConnectedPlayers().FirstOrDefault(player => player.PlayerContext?.DrivingVehicle == cyclops.Id);
        bool senderControlsHelm = pilot == null ? senderSimulates : pilot == context.Sender;

        CyclopsMetadata accepted = CyclopsMetadataAuthority.Merge(stored, requested, senderSimulates, senderControlsHelm);
        cyclops.Metadata = accepted;
        await SendUpdateToVisiblePlayersAsync(context, new EntityMetadataUpdate(cyclops.Id, accepted), cyclops, CyclopsMetadataAuthority.HelmWasRefused(requested, accepted));

        if (CyclopsMetadataAuthority.IsNewlyDestroyed(stored, accepted))
        {
            await DestroyDockedVehiclesAsync(context, cyclops);
        }
    }

    private async Task DestroyDockedVehiclesAsync(AuthProcessorContext context, Entity cyclops)
    {
        foreach (VehicleEntity docked in CyclopsMetadataAuthority.FindDockedVehicles(cyclops))
        {
            entitySimulation.EntityDestroyed(docked.Id);
            worldEntityManager.MovePlayerChildrenToRoot(docked);
            if (!worldEntityManager.TryDestroyEntity(docked.Id, out _))
            {
                continue;
            }
            logger.ZLogInformation($"Vehicle {docked.Id} was destroyed with the Cyclops {cyclops.Id} it was docked in");
            // Every client already lost it to the Cyclops' "OnKill"; this keeps a copy from staying anywhere
            foreach (Player player in playerManager.GetConnectedPlayers())
            {
                await context.SendAsync(new EntityDestroyed(docked.Id), player.SessionId);
            }
        }
    }

    /// <summary>
    ///     A client that started a second craft, or took a result that was not its player's, gets the fabricator's state back (see <see cref="ItemClaims" />).
    /// </summary>
    private MetadataUpdateResult? GateCrafterMetadata(Player sender, Entity entity, EntityMetadata metadata)
    {
        if (metadata is not CrafterMetadata update)
        {
            return null;
        }
        CrafterMetadata? stored = entity.Metadata as CrafterMetadata;
        if (itemClaims.AcceptCrafterUpdate(entity.Id, stored, update, sender))
        {
            entity.Metadata = update;
            return MetadataUpdateResult.Accept(update);
        }
        logger.ZLogInformation($"Player {sender.Name} changed fabricator {entity.Id} while it was not theirs to change: {update}");
        return stored != null ? MetadataUpdateResult.RejectAndCorrect(stored) : MetadataUpdateResult.Reject;
    }

    private async Task SendResultAsync(AuthProcessorContext context, Entity entity, MetadataUpdateResult result)
    {
        switch (result.Outcome)
        {
            case MetadataUpdateOutcome.ACCEPT:
                await SendUpdateToVisiblePlayersAsync(context, new EntityMetadataUpdate(entity.Id, result.Metadata), entity, false);
                break;
            case MetadataUpdateOutcome.ACCEPT_AND_ECHO:
                await SendUpdateToVisiblePlayersAsync(context, new EntityMetadataUpdate(entity.Id, result.Metadata), entity, true);
                break;
            case MetadataUpdateOutcome.REJECT_AND_CORRECT:
                await context.ReplyAsync(new EntityMetadataUpdate(entity.Id, result.Metadata));
                break;
        }
    }

    private async Task SendUpdateToVisiblePlayersAsync(AuthProcessorContext context, EntityMetadataUpdate packet, Entity entity, bool includeSender)
    {
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            bool updateVisibleToPlayer = player.CanSee(entity);
            if ((includeSender || player != context.Sender) && updateVisibleToPlayer)
            {
                await context.SendAsync(packet, player.SessionId);
            }
        }
    }

    private bool TryProcessMetadata(Player sendingPlayer, Entity entity, ref EntityMetadata metadata)
    {
        if (metadata is EscapePodMetadata requestedEscapePodMetadata)
        {
            if (entity is not EscapePodEntity)
            {
                logger.ZLogWarning($"Player {sendingPlayer.Name} tried applying Escape Pod metadata to non-Escape Pod entity {entity.Id}");
                return false;
            }
            metadata = EscapePodMetadataAuthority.Merge(entity.Metadata as EscapePodMetadata, requestedEscapePodMetadata);
            return true;
        }

        if (metadata is VehicleMetadata requestedVehicle)
        {
            Player? simulator = simulationOwnershipData.GetPlayerForLock(entity.Id);
            metadata = VehicleMetadataAuthority.Merge(entity.Metadata as VehicleMetadata, requestedVehicle, simulator == null || simulator == sendingPlayer);
            return true;
        }

        return metadata switch
        {
            MedicalCabinetMetadata => ProcessMedicalCabinetMetadata(sendingPlayer, entity),
            PlayerTimeCapsuleMetadata => ProcessPlayerTimeCapsuleMetadata(sendingPlayer, entity),

            // Allow metadata updates from any player by default
            _ => true
        };
    }

    private bool ProcessMedicalCabinetMetadata(Player sendingPlayer, Entity entity)
    {
        if (entity.TechType?.Name == "MedicalCabinet")
        {
            return true;
        }
        logger.ZLogWarningOnce($"Player {sendingPlayer.Name} tried applying medical cabinet metadata to {entity.TechType?.Name ?? "None"} entity {entity.Id}");
        return false;
    }

    /// <summary>
    ///     Only on the capsule's entity: on the rocket it would replace the rocket's stages and preflight checks.
    /// </summary>
    private bool ProcessPlayerTimeCapsuleMetadata(Player sendingPlayer, Entity entity)
    {
        if (entity is PlayerTimeCapsuleEntity)
        {
            return true;
        }
        logger.ZLogWarningOnce($"Player {sendingPlayer.Name} tried applying time capsule metadata to {entity.GetType().Name} {entity.Id}");
        return false;
    }
}

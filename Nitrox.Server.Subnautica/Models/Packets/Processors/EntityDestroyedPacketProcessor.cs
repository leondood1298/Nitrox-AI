using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntityDestroyedPacketProcessor(PlayerManager playerManager, EntitySimulation entitySimulation,
    WorldEntityManager worldEntityManager, ScannerRoomManager scannerRoomManager, EntityRegistry entityRegistry, ItemClaims itemClaims,
    SimulationOwnershipData simulationOwnershipData, ILogger<EntityDestroyedPacketProcessor> logger)
    : IAuthPacketProcessor<EntityDestroyed>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly ILogger<EntityDestroyedPacketProcessor> logger = logger;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ItemClaims itemClaims = itemClaims;

    public async Task Process(AuthProcessorContext context, EntityDestroyed packet)
    {
        // A player whose game ate or used an item that another player got first would destroy that player's item
        if (entityRegistry.TryGetEntityById(packet.Id, out Entity? held) && itemClaims.TryGetOtherHolder(held, context.Sender, out string? holderName))
        {
            await ItemClaimCorrections.PutBackAsync(context, held, holderName);
            return;
        }

        // A vehicle leaves the world only through here: say who removed it, before its lock is released below.
        // The reason (the last damage, the depth) is in the sender's game log ([VDK1]).
        if (held is VehicleEntity destroyedVehicle)
        {
            logger.ZLogInformation($"[VDK1] {DescribeVehicleDestruction(destroyedVehicle, context.Sender.Name, simulationOwnershipData.GetPlayerForLock(destroyedVehicle.Id)?.Name)}");
        }

        // First, so players hear that a camera lost its controller and dock before they hear that it is gone.
        await scannerRoomManager.EntityRemovedAsync(context.Sender, packet.Id);
        entitySimulation.EntityDestroyed(packet.Id);

        if (worldEntityManager.TryDestroyEntity(packet.Id, out Entity? entity))
        {
            if (entity is VehicleEntity vehicleEntity)
            {
                worldEntityManager.MovePlayerChildrenToRoot(vehicleEntity);
            }

            // Like a corpse (RemoveCreatureCorpseProcessor): the cell the server has for a creature that moves can be behind the
            // one where a client has it, and a reefback's children stay loaded with their reefback wherever it swims
            bool toEveryone = IsMovingCreature(entity);
            foreach (Player player in playerManager.GetConnectedPlayers())
            {
                bool isOtherPlayer = player != context.Sender;
                if (isOtherPlayer && (toEveryone || player.CanSee(entity)))
                {
                    await context.SendAsync(packet, player.SessionId);
                }
            }
        }
        else if (worldEntityManager.TryForgetCorpse(packet.Id))
        {
            // A predator ate the corpse (MeleeAttack.TryEat); the other clients still have it
            await context.SendToOthersAsync(packet);
        }
    }

    /// <summary>
    ///     A creature whose death destroys it (LiveMixin.destroyOnDeath), or anything else that may be a creature and moves.
    /// </summary>
    internal static bool IsMovingCreature(Entity entity)
    {
        return entity is WorldEntity worldEntity && RemoveCreatureCorpseProcessor.MayBeCreature(entity) && SimulationWhitelist.ShouldSimulateEntityMovement(worldEntity);
    }

    internal static string DescribeVehicleDestruction(VehicleEntity vehicle, string senderName, string? holderName)
    {
        string health = vehicle.Metadata is VehicleMetadata vehicleMetadata ? vehicleMetadata.Health.ToString("0.#") : "-";
        string holder = holderName == null ? "nobody" : holderName == senderName ? "the sender" : holderName;
        return $"Vehicle {vehicle.Id} {vehicle.TechType.Name} destroyed by {senderName} (simulated by {holder}) at {vehicle.Transform.Position} with last shared health {health}";
    }
}

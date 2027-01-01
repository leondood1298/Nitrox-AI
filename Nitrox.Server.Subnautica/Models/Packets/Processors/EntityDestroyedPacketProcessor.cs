using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntityDestroyedPacketProcessor(PlayerManager playerManager, EntitySimulation entitySimulation,
    WorldEntityManager worldEntityManager, EntityRegistry entityRegistry, ItemClaims itemClaims)
    : IAuthPacketProcessor<EntityDestroyed>
{
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ItemClaims itemClaims = itemClaims;

    public async Task Process(AuthProcessorContext context, EntityDestroyed packet)
    {
        // An item eaten or used by a client after another player got it first
        if (entityRegistry.TryGetEntityById(packet.Id, out Entity? held) && itemClaims.TryGetOtherHolder(held, context.Sender, out string? holderName))
        {
            await ItemClaimCorrections.PutBackAsync(context, held, holderName);
            return;
        }

        entitySimulation.EntityDestroyed(packet.Id);

        if (worldEntityManager.TryDestroyEntity(packet.Id, out Entity? entity))
        {
            if (entity is VehicleEntity vehicleEntity)
            {
                worldEntityManager.MovePlayerChildrenToRoot(vehicleEntity);
            }

            // Our cell for a moving creature can be behind the client's (see RemoveCreatureCorpseProcessor)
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

    internal static bool IsMovingCreature(Entity entity)
    {
        return entity is WorldEntity worldEntity && RemoveCreatureCorpseProcessor.MayBeCreature(entity) && SimulationWhitelist.ShouldSimulateEntityMovement(worldEntity);
    }
}

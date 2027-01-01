using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntityDestroyedPacketProcessor(PlayerManager playerManager, EntitySimulation entitySimulation, WorldEntityManager worldEntityManager) : IAuthPacketProcessor<EntityDestroyed>
{
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;

    public async Task Process(AuthProcessorContext context, EntityDestroyed packet)
    {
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

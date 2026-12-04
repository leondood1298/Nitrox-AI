using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class RemoveCreatureCorpseProcessor(IPacketSender packetSender, PlayerManager playerManager,
    EntitySimulation entitySimulation, WorldEntityManager worldEntityManager,
    ScannerRoomManager scannerRoomManager, EntityRegistry entityRegistry, ILogger<RemoveCreatureCorpseProcessor> logger) : IAuthPacketProcessor<RemoveCreatureCorpse>
{
    private readonly IPacketSender packetSender = packetSender;
    private readonly PlayerManager playerManager = playerManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<RemoveCreatureCorpseProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, RemoveCreatureCorpse packet)
    {
        if (scannerRoomManager.IsScannerCamera(packet.CreatureId))
        {
            return;
        }
        // Every client moves its copy there
        if (!packet.DeathPosition.IsFinite() || !IsFinite(packet.DeathRotation))
        {
            logger.ZLogWarning($"Ignoring the corpse of {packet.CreatureId} from {context.Sender.Name}: its place is not finite");
            return;
        }
        // A player picked the living creature up before the death reached the server: it is that player's item now, and their
        // pickup made the other clients respawn it in their inventory. Also no player can remove a vehicle, a base or a player this way.
        if (entityRegistry.TryGetEntityById(packet.CreatureId, out Entity? current) && !MayBeCreature(current))
        {
            logger.ZLogDebug($"Not removing the corpse of {packet.CreatureId} for {context.Sender.Name}: it is now a {current.GetType().Name} ({current.TechType.Name})");
            return;
        }
        entitySimulation.EntityDestroyed(packet.CreatureId);

        if (worldEntityManager.TryDestroyEntity(packet.CreatureId, out Entity entity))
        {
            worldEntityManager.RememberCorpse(entity.Id);
            foreach (Player player in playerManager.GetConnectedPlayers())
            {
                player.OutOfCellVisibleEntities.Remove(entity.Id);
            }

            // Not filtered by visibility because the server position of a creature can be outdated
            // and a player who still has it loaded would then keep it alive
            await context.SendToOthersAsync(packet);
        }
    }

    /// <summary>
    ///     Whether the entity can be a living creature in the world, rather than an item in an inventory or a container, or something
    ///     of its own kind in the world (a vehicle, a base piece, a player, a respawner). A living fish released in a base is a plain global root entity.
    /// </summary>
    internal static bool MayBeCreature(Entity entity)
    {
        return entity is WorldEntity and not CellRootEntity and not CreatureRespawnEntity &&
               (entity is not GlobalRootEntity || entity.GetType() == typeof(GlobalRootEntity));
    }

    private static bool IsFinite(NitroxQuaternion rotation) =>
        float.IsFinite(rotation.X) && float.IsFinite(rotation.Y) && float.IsFinite(rotation.Z) && float.IsFinite(rotation.W);
}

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
        // A player picked the living creature up before the death reached the server: it is that player's item now, and their
        // pickup made every other game respawn it in their inventory
        if (entityRegistry.TryGetEntityById(packet.CreatureId, out Entity? current) && !IsInTheWorld(current))
        {
            logger.ZLogDebug($"Not removing the corpse of {packet.CreatureId} for {context.Sender.Name}: it is now a {current.GetType().Name} ({current.TechType.Name})");
            return;
        }
        entitySimulation.EntityDestroyed(packet.CreatureId);

        if (worldEntityManager.TryDestroyEntity(packet.CreatureId, out Entity entity))
        {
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
    ///     Whether the entity can be a creature that died where it lives, rather than an item in an inventory or a container.
    /// </summary>
    internal static bool IsInTheWorld(Entity entity) => entity is WorldEntity;
}

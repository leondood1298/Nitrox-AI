using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Only when a crash home's crashfish is gone does the home wait <see cref="RESPAWN_DELAY_SECONDS" /> and make a new one, as in the game.
///     The many ways a crashfish goes all end in <see cref="EntityRegistry.RemoveEntity" />, so the home is released there.
/// </summary>
internal sealed class CrashHomeRespawns
{
    // CrashHome.respawnDelay
    public const float RESPAWN_DELAY_SECONDS = 1200f;

    private static readonly NitroxTechType crashTechType = new("Crash");

    private readonly EntityRegistry entityRegistry;
    private readonly ILogger<CrashHomeRespawns> logger;
    private readonly IPacketSender packetSender;
    private readonly TimeService timeService;

    public CrashHomeRespawns(EntityRegistry entityRegistry, TimeService timeService, IPacketSender packetSender, ILogger<CrashHomeRespawns> logger)
    {
        this.entityRegistry = entityRegistry;
        this.timeService = timeService;
        this.packetSender = packetSender;
        this.logger = logger;
        entityRegistry.EntityRemoved += OnEntityRemoved;
    }

    /// <inheritdoc cref="RepairAfterLoad(IReadOnlyCollection{Entity})" />
    public int RepairAfterLoad() => RepairAfterLoad(entityRegistry.GetAllEntities());

    internal static List<Entity> ReleaseHomesOf(IEnumerable<Entity> entities, NitroxId crashId, float now)
    {
        List<Entity> homes = [.. entities.Where(entity => entity.Metadata is CrashHomeMetadata { SpawnedCrashId.HasValue: true } metadata && metadata.SpawnedCrashId.Value.Equals(crashId))];
        foreach (Entity home in homes)
        {
            home.Metadata = new CrashHomeMetadata(now + RESPAWN_DELAY_SECONDS, Optional.Empty);
        }
        return homes;
    }

    /// <summary>
    ///     A home with no crashfish and none on the way makes one at once when next loaded, as CrashHome.Start does.
    /// </summary>
    internal static int RepairAfterLoad(IReadOnlyCollection<Entity> entities)
    {
        HashSet<NitroxId> crashIds = [.. entities.Where(IsCrash).Select(entity => entity.Id)];
        int repaired = 0;
        foreach (Entity home in entities)
        {
            if (home.Metadata is not CrashHomeMetadata metadata || metadata.SpawnTime >= 0)
            {
                continue;
            }
            if (metadata.SpawnedCrashId.HasValue && crashIds.Contains(metadata.SpawnedCrashId.Value))
            {
                continue;
            }
            home.Metadata = new CrashHomeMetadata(0, Optional.Empty);
            repaired++;
        }
        return repaired;
    }

    private static bool IsCrash(Entity entity) => crashTechType.Equals(entity.TechType);

    private void OnEntityRemoved(Entity removed)
    {
        if (!IsCrash(removed))
        {
            return;
        }
        float now = (float)timeService.GameTime.TotalSeconds;
        List<Entity> homes = ReleaseHomesOf(entityRegistry.GetAllEntities(), removed.Id, now);
        foreach (Entity home in homes)
        {
            logger.ZLogInformation($"Crashfish {removed.Id} is gone: its home {home.Id} makes the next one at {now + RESPAWN_DELAY_SECONDS:F0} s (now {now:F0} s)");
        }
        if (homes.Count > 0)
        {
            _ = BroadcastAsync(homes);
        }
    }

    // Async because the removal that released the homes runs inside the registry and cannot wait for the network
    private async Task BroadcastAsync(List<Entity> homes)
    {
        try
        {
            foreach (Entity home in homes)
            {
                await packetSender.SendPacketToAllAsync(new EntityMetadataUpdate(home.Id, home.Metadata));
            }
        }
        catch (Exception ex)
        {
            logger.ZLogError(ex, $"Could not tell the players about {homes.Count} released crash homes");
        }
    }
}

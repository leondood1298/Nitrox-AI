using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Services;

/// <summary>
///     Runs <see cref="EntitySimulation.AuditLocks" /> every few seconds.
/// </summary>
internal sealed class SimulationAuditService(EntitySimulation entitySimulation, ILogger<SimulationAuditService> logger) : BackgroundService
{
    private static readonly TimeSpan AUDIT_INTERVAL = TimeSpan.FromSeconds(3);

    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly ILogger<SimulationAuditService> logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(AUDIT_INTERVAL);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                List<SimulatedEntity> ownershipChanges = [];
                entitySimulation.AuditLocks(DateTimeOffset.UtcNow, ownershipChanges);
                await entitySimulation.BroadcastSimulationChanges(ownershipChanges);
            }
            catch (Exception ex)
            {
                logger.ZLogError(ex, $"The audit of the simulation locks failed; it runs again in {AUDIT_INTERVAL.TotalSeconds} s");
            }
        }
    }
}

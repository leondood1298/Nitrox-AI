using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Stored state of base power sources. Only the simulating player may set the level and fuel progress.
/// </summary>
internal sealed class BasePowerManager(EntityRegistry entityRegistry, SimulationOwnershipData simulationOwnershipData, BasePowerDiagnostics diagnostics, ILogger<BasePowerManager> logger)
{
    // Slack for float rounding outside the range; the value is clamped
    private const float POWER_TOLERANCE = 0.01f;

    // Clients batch a fraction of a second of use, so a nuclear reactor's full capacity is never a real request
    internal const float MAX_CONSUMPTION_PER_REQUEST = BasePowerSourceTypes.NUCLEAR_MAX_POWER;

    // From here up ThermalPlant.AddPower gives full output and ThermalPlant.UpdateUI a full gauge
    internal const float MAX_THERMAL_TEMPERATURE = 100f;

    private readonly Lock stateLock = new();

    // A refused sender keeps showing what it sent unless it is given the stored state back
    public MetadataUpdateResult AcceptState(Player sender, Entity source, PowerSourceMetadata requested)
    {
        if (TryAccept(sender, source, requested, out PowerSourceMetadata? accepted, out string reason))
        {
            diagnostics.RecordAccepted(source.Id, sender.SessionId, accepted);
            if (diagnostics.TraceEnabled)
            {
                logger.ZLogInformation($"[BasePower] accepted {accepted.SourceType} source {source.Id}: {accepted.Power:F2}, fuel progress {accepted.FuelConsumed:F2}, simulated by {sender.Name} #{sender.SessionId}");
            }
            return MetadataUpdateResult.Accept(accepted);
        }

        PowerSourceMetadata? stored = source.Metadata as PowerSourceMetadata;
        diagnostics.RecordRejected(source.Id, sender.SessionId, stored ?? WithinLimits(requested), reason);
        return stored != null ? MetadataUpdateResult.RejectAndCorrect(stored) : MetadataUpdateResult.Reject;
    }

    // The source was destroyed while the state travelled, or only exists on that client
    public void RejectUnknownSource(Player sender, NitroxId sourceId)
    {
        diagnostics.RecordRejected(sourceId, sender.SessionId, new PowerSourceMetadata(0f, 0f, BasePowerSourceType.UNKNOWN), "unknown source entity");
    }

    // Every player near the plant reports it. It only rises (ThermalPlant.QueryTemperature uses Mathf.Max), so only a rise is news.
    public MetadataUpdateResult AcceptTemperature(Entity source, ThermalPlantMetadata report)
    {
        return TryApplyTemperature(source, report)
            ? MetadataUpdateResult.Accept(new ThermalPlantMetadata(Math.Min(report.Temperature, MAX_THERMAL_TEMPERATURE)))
            : MetadataUpdateResult.Reject;
    }

    // An entity has one metadata slot: other metadata would erase the power state and the source would come back full on the next join
    public MetadataUpdateResult RejectReplacement(Player sender, Entity source, EntityMetadata metadata)
    {
        logger.ZLogWarning($"[BasePower] Player {sender.Name} tried replacing the power state of source {source.Id} with {metadata.GetType().Name}");
        return MetadataUpdateResult.Reject;
    }

    public bool TryAccept(Player sender, Entity source, PowerSourceMetadata requested, [NotNullWhen(true)] out PowerSourceMetadata? accepted, out string reason)
    {
        lock (stateLock)
        {
            accepted = null;
            reason = Validate(sender, source, requested);
            if (reason.Length > 0)
            {
                return false;
            }

            BasePowerSourceTypes.TryGetMaxPower(requested.SourceType, out float maxPower);
            BasePowerSourceTypes.TryGetMaxFuelProgress(requested.SourceType, out float maxFuelProgress);
            // The thermal plant temperature shares this slot and comes from any player's reports, so keep it
            accepted = new PowerSourceMetadata(Math.Clamp(requested.Power, 0f, maxPower), Math.Clamp(requested.FuelConsumed, 0f, maxFuelProgress),
                requested.SourceType, GetStoredTemperature(source.Metadata));
            source.Metadata = accepted;
            return true;
        }
    }

    // Stored inside the power state when the source has one, so the report does not replace that state
    public bool TryApplyTemperature(Entity source, ThermalPlantMetadata report)
    {
        // Any player may report a temperature; it must not replace the metadata of anything else
        if (!float.IsFinite(report.Temperature) || !IsThermalPlant(source))
        {
            return false;
        }
        float temperature = Math.Min(report.Temperature, MAX_THERMAL_TEMPERATURE);
        lock (stateLock)
        {
            switch (source.Metadata)
            {
                case PowerSourceMetadata state when temperature > state.Temperature:
                    source.Metadata = state.WithTemperature(temperature);
                    return true;
                case PowerSourceMetadata:
                    return false;
                case ThermalPlantMetadata plain when temperature <= plain.Temperature:
                    return false;
                default:
                    source.Metadata = new ThermalPlantMetadata(temperature);
                    return true;
            }
        }
    }

    /// <summary>
    ///     Energy taken from a source the consumer does not simulate goes to the simulating player; when nobody simulates it, the server applies it.
    /// </summary>
    public ConsumptionRoute RouteConsumption(Player consumer, Entity source, float amount, out Player? simulator, out PowerSourceMetadata? accepted)
    {
        ConsumptionRoute route = ConsumptionRoute.REJECTED;
        string reason = "";
        PowerSourceMetadata? stored;
        lock (stateLock)
        {
            simulator = simulationOwnershipData.GetPlayerForLock(source.Id);
            accepted = null;
            if (!IsPowerSource(source))
            {
                // Passed on, the simulating client would find no power source and give the entity's simulation up
                reason = $"{source.GetType().Name} {source.TechType?.Name ?? "None"} is not a base power source";
            }
            else if (!float.IsFinite(amount) || amount <= 0f || amount > MAX_CONSUMPTION_PER_REQUEST)
            {
                reason = $"amount {amount} is outside 0-{MAX_CONSUMPTION_PER_REQUEST}";
            }
            else if (simulator == consumer)
            {
                // Already part of the level it simulates
                reason = "sender simulates this source itself";
            }
            else if (simulator != null)
            {
                route = ConsumptionRoute.FORWARD_TO_SIMULATOR;
            }
            else if (source.Metadata is PowerSourceMetadata current)
            {
                accepted = current.WithPower(Math.Max(0f, current.Power - amount));
                source.Metadata = accepted;
                route = ConsumptionRoute.APPLIED_BY_SERVER;
            }
            else
            {
                reason = "source has no stored power state and no simulation owner";
            }
            stored = source.Metadata as PowerSourceMetadata;
        }

        diagnostics.RecordConsumption(source.Id, consumer.SessionId, simulator?.SessionId, amount, route, stored, reason);
        return route;
    }

    public List<SourceSnapshot> GetSources()
    {
        lock (stateLock)
        {
            return entityRegistry.GetAllEntities()
                                 .Where(entity => entity.Metadata is PowerSourceMetadata)
                                 .Select(entity => new SourceSnapshot(entity, (PowerSourceMetadata)entity.Metadata, simulationOwnershipData.GetPlayerForLock(entity.Id)))
                                 .ToList();
        }
    }

    // What a rejection is recorded with when the source has no stored state yet
    private static PowerSourceMetadata WithinLimits(PowerSourceMetadata requested)
    {
        BasePowerSourceTypes.TryGetMaxPower(requested.SourceType, out float maxPower);
        float power = float.IsFinite(requested.Power) ? Math.Clamp(requested.Power, 0f, maxPower) : 0f;
        return new PowerSourceMetadata(power, requested.FuelConsumed, requested.SourceType);
    }

    internal static float GetStoredTemperature(EntityMetadata? metadata) => metadata switch
    {
        PowerSourceMetadata powerSource => powerSource.Temperature,
        ThermalPlantMetadata thermalPlant => thermalPlant.Temperature,
        _ => 0f
    };

    private string Validate(Player sender, Entity source, PowerSourceMetadata requested)
    {
        // A client that lost or never had the simulation would otherwise overwrite the level with a stale one
        if (simulationOwnershipData.GetPlayerForLock(source.Id) != sender)
        {
            return "sender does not own source simulation";
        }
        if (!BasePowerSourceTypes.TryGetMaxPower(requested.SourceType, out float maxPower))
        {
            return "unknown source type";
        }
        if (!IsCompatibleEntity(source, requested.SourceType))
        {
            return $"source type {requested.SourceType} is incompatible with {source.GetType().Name}";
        }
        if (!HasCompatibleTechType(source, requested.SourceType))
        {
            return $"source type {requested.SourceType} does not match tech type {source.TechType}";
        }
        if (!float.IsFinite(requested.Power) || requested.Power < -POWER_TOLERANCE || requested.Power > maxPower + POWER_TOLERANCE)
        {
            return $"power {requested.Power} is outside 0-{maxPower}";
        }
        BasePowerSourceTypes.TryGetMaxFuelProgress(requested.SourceType, out float maxFuelProgress);
        if (!float.IsFinite(requested.FuelConsumed) || requested.FuelConsumed < -POWER_TOLERANCE || requested.FuelConsumed > maxFuelProgress + POWER_TOLERANCE)
        {
            return $"fuel progress {requested.FuelConsumed} is outside 0-{maxFuelProgress}";
        }
        if (source.Metadata is PowerSourceMetadata current && current.SourceType != BasePowerSourceType.UNKNOWN && current.SourceType != requested.SourceType)
        {
            return $"source type changed from {current.SourceType} to {requested.SourceType}";
        }
        return "";
    }

    private static bool IsCompatibleEntity(Entity entity, BasePowerSourceType sourceType) => sourceType switch
    {
        BasePowerSourceType.SOLAR or BasePowerSourceType.THERMAL => entity is ModuleEntity,
        BasePowerSourceType.BIOREACTOR or BasePowerSourceType.NUCLEAR => entity is InteriorPieceEntity,
        BasePowerSourceType.ESCAPE_POD => entity is EscapePodPowerCellEntity,
        _ => false
    };

    private static bool HasCompatibleTechType(Entity entity, BasePowerSourceType sourceType)
    {
        string techType = entity.TechType?.Name ?? "None";
        if (techType == "None" && entity is not EscapePodPowerCellEntity)
        {
            return true;
        }
        return GetSourceType(entity) == sourceType;
    }

    // A Lifepod cell carries no tech type; its entity type says what it is.
    private static BasePowerSourceType GetSourceType(Entity entity) => entity is EscapePodPowerCellEntity ? BasePowerSourceType.ESCAPE_POD : entity.TechType?.Name switch
    {
        "SolarPanel" => BasePowerSourceType.SOLAR,
        "ThermalPlant" => BasePowerSourceType.THERMAL,
        "Bioreactor" or "BaseBioReactor" => BasePowerSourceType.BIOREACTOR,
        "NuclearReactor" or "BaseNuclearReactor" => BasePowerSourceType.NUCLEAR,
        _ => BasePowerSourceType.UNKNOWN
    };

    // A source that has not reported its state yet (just built, or a Lifepod cell) is known by its entity type.
    private static bool IsPowerSource(Entity entity) =>
        entity.Metadata is PowerSourceMetadata ||
        (entity is ModuleEntity or InteriorPieceEntity or EscapePodPowerCellEntity && GetSourceType(entity) != BasePowerSourceType.UNKNOWN);

    private static bool IsThermalPlant(Entity entity) => entity is ModuleEntity && entity.Metadata switch
    {
        PowerSourceMetadata state => state.SourceType == BasePowerSourceType.THERMAL,
        ThermalPlantMetadata => true,
        _ => GetSourceType(entity) == BasePowerSourceType.THERMAL
    };

    internal readonly record struct SourceSnapshot(Entity Source, PowerSourceMetadata State, Player? Simulator);
}

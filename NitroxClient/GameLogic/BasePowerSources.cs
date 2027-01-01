using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Bases;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Base power sources and Lifepod power cells. The simulating client generates their power and broadcasts the level
///     as entity metadata.
/// </summary>
public sealed class BasePowerSources(IPacketSender packetSender, SimulationOwnership simulationOwnership)
{
    private const float BROADCAST_THROTTLE_SECONDS = 1f;

    // Remote copies can drift while the level is pinned. The server's basepower command calls a source silent for three times as long frozen.
    private const float UNCHANGED_HEARTBEAT_SECONDS = 30f;

    private const float CHANGE_FRACTION_OF_CAPACITY = 0.01f;

    private const float MIN_CHANGE = 0.001f;

    // A new simulating client goes on from the last state sent, so with the throttle a hand-over loses about a second of production
    internal const float MAX_UNSENT_CHANGE = 0.5f;

    private readonly Dictionary<NitroxId, Broadcast> lastBroadcastBySource = [];
    private readonly HashSet<NitroxId> handedBackSources = [];

    public readonly record struct Broadcast(float Time, float Power, float FuelConsumed);

    public static bool IsRebuildingBases() => BuildingHandler.Main && BuildingHandler.Main.Resyncing;

    // Not while rebuilding bases from a resync: a reactor back before its rods would zero its fuel progress (BaseNuclearReactor.ProducePower)
    public static bool CanSimulate(bool hasId, bool simulatedLocally, bool rebuildingBases)
    {
        if (!hasId)
        {
            return true;
        }
        return simulatedLocally && !rebuildingBases;
    }

    public static bool ShouldBroadcast(Broadcast? last, float now, float power, float maxPower, float fuelConsumed)
    {
        if (last is not { } previous)
        {
            return true;
        }
        if (fuelConsumed < previous.FuelConsumed)
        {
            // A rod or item was used up and the progress started over; a base handed over before this was sent would use up the next one early
            return true;
        }
        float elapsed = now - previous.Time;
        if (elapsed < BROADCAST_THROTTLE_SECONDS)
        {
            return false;
        }
        if (elapsed >= UNCHANGED_HEARTBEAT_SECONDS)
        {
            return true;
        }
        float worthSending = Math.Min(Math.Max(maxPower * CHANGE_FRACTION_OF_CAPACITY, MIN_CHANGE), MAX_UNSENT_CHANGE);
        // Running empty and filling up are never held back. Full has a margin, or a full panel a lamp draws from would be sent over and over.
        float full = maxPower - worthSending;
        if ((previous.Power <= 0f) != (power <= 0f) || (previous.Power >= full) != (power >= full))
        {
            return true;
        }
        return Math.Abs(power - previous.Power) >= worthSending || Math.Abs(fuelConsumed - previous.FuelConsumed) >= worthSending;
    }

    public static BasePowerSourceType GetSourceType(Component component)
    {
        if (TryGetOwner(component, out SolarPanel _))
        {
            return BasePowerSourceType.SOLAR;
        }
        if (TryGetOwner(component, out ThermalPlant _))
        {
            return BasePowerSourceType.THERMAL;
        }
        if (TryGetOwner(component, out BaseBioReactor _))
        {
            return BasePowerSourceType.BIOREACTOR;
        }
        if (TryGetOwner(component, out BaseNuclearReactor _))
        {
            return BasePowerSourceType.NUCLEAR;
        }
        return IsEscapePodCell(component) ? BasePowerSourceType.ESCAPE_POD : BasePowerSourceType.UNKNOWN;
    }

    public static bool IsEscapePodCell(Component component) => component && TryGetOwner(component, out RegeneratePowerSource _);

    public static float GetFuelConsumed(Component component)
    {
        if (TryGetOwner(component, out BaseBioReactor bioReactor))
        {
            return bioReactor._toConsume;
        }
        if (TryGetOwner(component, out BaseNuclearReactor nuclearReactor))
        {
            return nuclearReactor._toConsume;
        }
        return 0f;
    }

    public static void SetFuelConsumed(Component component, BasePowerSourceType sourceType, float fuelConsumed)
    {
        BasePowerSourceTypes.TryGetMaxFuelProgress(sourceType, out float maximum);
        float accepted = Mathf.Clamp(fuelConsumed, 0f, maximum);
        if (sourceType == BasePowerSourceType.BIOREACTOR && TryGetOwner(component, out BaseBioReactor bioReactor))
        {
            bioReactor._toConsume = accepted;
        }
        else if (sourceType == BasePowerSourceType.NUCLEAR && TryGetOwner(component, out BaseNuclearReactor nuclearReactor))
        {
            nuclearReactor._toConsume = accepted;
        }
    }

    public static float GetTemperature(Component component) => TryGetOwner(component, out ThermalPlant thermalPlant) ? thermalPlant.temperature : 0f;

    // Inactive objects are included: a joining player's base is put together inactive, and its reactors' fuel progress is applied then
    private static bool TryGetOwner<T>(Component component, out T owner) where T : Component
    {
        owner = component as T;
        return owner || component.TryGetComponentInParent(out owner, true);
    }

    public bool GeneratesHere(Component owner) => !owner.TryGetNitroxId(out NitroxId sourceId) || simulationOwnership.HasAnyLockType(sourceId);

    public bool CanSimulate(Component owner)
    {
        bool hasId = owner.TryGetNitroxId(out NitroxId sourceId);
        return CanSimulate(hasId, hasId && simulationOwnership.HasAnyLockType(sourceId), IsRebuildingBases());
    }

    // The game calls PowerSource.SetPower only to regenerate a Lifepod cell (RegeneratePowerSource.Start); only the simulating client refills it
    public bool SetsPowerHere(PowerSource source)
    {
        // The cell check last, as it searches the hierarchy
        return !source.TryGetNitroxId(out NitroxId sourceId) || simulationOwnership.HasAnyLockType(sourceId) || !IsEscapePodCell(source);
    }

    // A cell has no update of its own: called after its level was set and from its once-a-second relay check
    public void BroadcastIfSimulatedCell(PowerSource source)
    {
        if (!source || !source.TryGetNitroxId(out NitroxId sourceId) || !simulationOwnership.HasAnyLockType(sourceId) || !IsEscapePodCell(source))
        {
            return;
        }
        BroadcastIfSimulated(source, source);
    }

    /// <returns>False if the game's own PowerSource.ModifyPower has to run.</returns>
    public bool TryGenerateWithoutPowerRequirement(PowerSource source, float amount, ref float consumed, ref bool result)
    {
        // PowerSource.ModifyPower ignores additions in Creative, but other players depend on what a Creative player's source generates
        if (GameModeUtils.RequiresPower() || amount <= 0f || !source.TryGetNitroxId(out NitroxId sourceId) || !simulationOwnership.HasAnyLockType(sourceId))
        {
            return false;
        }

        result = amount <= source.maxPower - source.power;
        consumed = amount;
        source.power = Math.Max(0f, Math.Min(source.power + amount, source.maxPower));
        return true;
    }

    public void BroadcastIfSimulated(Component owner, PowerSource source)
    {
        if (!source || !owner.TryGetNitroxId(out NitroxId sourceId) || !CanSimulate(true, simulationOwnership.HasAnyLockType(sourceId), IsRebuildingBases()))
        {
            return;
        }
        PowerSourceMetadata state = new(source.power, GetFuelConsumed(owner), GetSourceType(owner), GetTemperature(owner));
        if (TryCreateUpdate(sourceId, state, source.maxPower, Time.realtimeSinceStartup, out EntityMetadataUpdate update))
        {
            packetSender.Send(update);
        }
    }

    internal bool TryCreateUpdate(NitroxId sourceId, PowerSourceMetadata state, float maxPower, float now, out EntityMetadataUpdate update)
    {
        update = null;
        if (state.SourceType == BasePowerSourceType.UNKNOWN)
        {
            return false;
        }
        Broadcast? last = lastBroadcastBySource.TryGetValue(sourceId, out Broadcast previous) ? previous : null;
        if (!ShouldBroadcast(last, now, state.Power, maxPower, state.FuelConsumed))
        {
            return false;
        }
        lastBroadcastBySource[sourceId] = new Broadcast(now, state.Power, state.FuelConsumed);
        update = new EntityMetadataUpdate(sourceId, state);
        return true;
    }

    public ForwardedDraw DecideForwardedDraw(NitroxId sourceId, bool simulatedLocally, bool sourceObjectExists, bool finishedLoading)
    {
        if (!simulatedLocally)
        {
            return ForwardedDraw.IGNORE;
        }
        if (sourceObjectExists)
        {
            return ForwardedDraw.APPLY;
        }
        // While loading, a missing object is still about to spawn. Handing back more than once would only pass it around.
        if (!finishedLoading || !handedBackSources.Add(sourceId))
        {
            return ForwardedDraw.IGNORE;
        }
        return ForwardedDraw.HAND_BACK;
    }

    public void Forget(NitroxId sourceId)
    {
        lastBroadcastBySource.Remove(sourceId);
        handedBackSources.Remove(sourceId);
    }
}

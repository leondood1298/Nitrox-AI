using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Reports energy we consumed from base power sources a remote player simulates, whose next broadcast would otherwise
///     overwrite the draw. Consumers that run on every client draw through <see cref="ConsumeEnergy" />.
/// </summary>
public sealed class BasePowerConsumptionForwarder(IPacketSender packetSender, SimulationOwnership simulationOwnership)
{
    private readonly BasePowerConsumptionLedger ledger = new();
    private int consumerDepth;

    public bool IsConsumerActive => consumerDepth > 0;

    public void EnterConsumer() => consumerDepth++;

    /// <returns>Whether we simulate the consumer. Only then does <see cref="ExitConsumer" /> have to follow.</returns>
    public bool EnterConsumerIfSimulated(Component consumer)
    {
        // A consumer without an id draws on every client and must not be reported once per player
        if (!consumer.TryGetNitroxId(out NitroxId consumerId) || !simulationOwnership.HasAnyLockType(consumerId))
        {
            return false;
        }
        EnterConsumer();
        return true;
    }

    public void ExitConsumer()
    {
        if (consumerDepth > 0)
        {
            consumerDepth--;
        }
    }

    // A relay drains its sources in an order that differs per client (PowerSource.Start connects after a random delay)
    public static SharedConsumerDraw GetSharedConsumerDraw(bool hasId, bool simulatedLocally)
    {
        if (!hasId)
        {
            return SharedConsumerDraw.LOCAL_ONLY;
        }
        return simulatedLocally ? SharedConsumerDraw.DRAW_AND_REPORT : SharedConsumerDraw.NONE;
    }

    public bool ConsumeEnergy(Component consumer, IPowerInterface powerInterface, float amount, out float amountConsumed)
    {
        NitroxId consumerId = null;
        bool hasId = consumer && consumer.TryGetNitroxId(out consumerId);
        switch (GetSharedConsumerDraw(hasId, hasId && simulationOwnership.HasAnyLockType(consumerId)))
        {
            case SharedConsumerDraw.DRAW_AND_REPORT:
                EnterConsumer();
                try
                {
                    return PowerSystem.ConsumeEnergy(powerInterface, amount, out amountConsumed);
                }
                finally
                {
                    ExitConsumer();
                }
            case SharedConsumerDraw.NONE:
                amountConsumed = 0f;
                return false;
            default:
                return PowerSystem.ConsumeEnergy(powerInterface, amount, out amountConsumed);
        }
    }

    // After PowerSource.ModifyPower; the consumed amount the game gives out is the requested one in modes without power requirements
    public void SourceLevelChanged(PowerSource source, float levelBefore)
    {
        float consumed = levelBefore - source.power;
        if (consumed <= 0f)
        {
            return;
        }
        if (IsConsumerActive && source.TryGetNitroxId(out NitroxId sourceId) && !simulationOwnership.HasAnyLockType(sourceId))
        {
            RecordConsumption(sourceId, consumed);
            // The simulating client takes the draw off and sends what is left
            source.power = levelBefore;
        }
    }

    public void RecordConsumption(NitroxId sourceId, float consumed)
    {
        // Our own simulation of this source already includes the draw and will broadcast it
        if (!IsConsumerActive || simulationOwnership.HasAnyLockType(sourceId))
        {
            return;
        }
        ledger.Record(sourceId, consumed);
    }

    public void Flush(float now)
    {
        foreach (KeyValuePair<NitroxId, float> due in ledger.TakeDue(now))
        {
            packetSender.Send(new BasePowerSourceConsume(due.Key, due.Value));
        }
    }
}

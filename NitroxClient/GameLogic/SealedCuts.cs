using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor;
using NitroxClient.Helpers;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Laser cutting into something sealed by several players at once. Every client adds up all cuts, but only the server
///     decides when it opens; the client whose cut completed the total opens it (see <see cref="SealedCut" />).
/// </summary>
public class SealedCuts
{
    // Large enough that Sealed.Weld (Mathf.Approximately) does not take it for the open amount
    internal const float OPEN_MARGIN = 0.01f;

    private const float REPORT_INTERVAL_SECONDS = 0.2f;

    private readonly ThrottledPacketSender throttledPacketSender;
    private readonly EntityMetadataManager entityMetadataManager;

    private bool finishing;

    public SealedCuts(ThrottledPacketSender throttledPacketSender, EntityMetadataManager entityMetadataManager)
    {
        this.throttledPacketSender = throttledPacketSender;
        this.entityMetadataManager = entityMetadataManager;
    }

    /// <summary>
    ///     The local copy stays just short of open until the server says so.
    /// </summary>
    internal static float LocalCut(float openedAmount, float maxAmount, float amount, bool finishing)
    {
        if (finishing)
        {
            return amount;
        }
        return Math.Max(0f, Math.Min(amount, maxAmount - OPEN_MARGIN - openedAmount));
    }

    internal static float AmountWithRemoteCut(float openedAmount, float maxAmount, float amount)
    {
        return Math.Max(openedAmount, Math.Min(openedAmount + Math.Max(0f, amount), maxAmount - OPEN_MARGIN));
    }

    public float BeforeCut(Sealed sealedObject, float amount)
    {
        return LocalCut(sealedObject.openedAmount, sealedObject.maxOpenedAmount, amount, finishing);
    }

    public void Cut(Sealed sealedObject, NitroxId id, float amount)
    {
        if (finishing || amount <= 0f)
        {
            return;
        }
        entityMetadataManager.TryExtract(sealedObject, out EntityMetadata state);
        SealedCut cut = new(id, amount, sealedObject.maxOpenedAmount, state, false);
        throttledPacketSender.SendThrottled(cut, packet => (typeof(SealedCut), packet.Id), REPORT_INTERVAL_SECONDS,
                                            (pending, next) => new SealedCut(next.Id, pending.Amount + next.Amount, next.MaxAmount, next.State, false));
    }

    public void AddRemoteCut(GameObject gameObject, float amount)
    {
        if (!gameObject.TryGetComponent(out Sealed sealedObject) || !sealedObject._sealed)
        {
            return;
        }
        float openedAmount = AmountWithRemoteCut(sealedObject.openedAmount, sealedObject.maxOpenedAmount, amount);
        SealedDoorMetadataProcessor.ApplySealedState(sealedObject, true, openedAmount);
    }

    /// <summary>
    ///     The local player's cut completed the total: the game opens the thing as its own cut would.
    /// </summary>
    public void Finish(GameObject gameObject)
    {
        if (!gameObject.TryGetComponent(out Sealed sealedObject) || !sealedObject._sealed)
        {
            return;
        }
        finishing = true;
        try
        {
            sealedObject.Weld(sealedObject.maxOpenedAmount);
        }
        finally
        {
            finishing = false;
        }
    }
}

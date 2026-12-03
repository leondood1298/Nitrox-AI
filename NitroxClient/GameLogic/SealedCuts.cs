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
///     Laser cutting into something sealed (a wreck's door, a sealed supply crate) that several players can cut at once.
///     Each game cuts its own copy at once and sends what it cut; the others add it to theirs, so two cutters are twice as
///     fast as one, as they would be in one game. The server adds all cuts up and decides when the thing is open: no game
///     opens it by its own cutting, the one whose cut completed the total opens it when the server says so, and the others
///     get the open state at the same moment (see <see cref="SealedCut" />).
/// </summary>
public class SealedCuts
{
    /// <summary>
    ///     How far below the open amount a game's own copy stops while it waits for the server. Large enough that
    ///     Sealed.Weld does not take it for the open amount (Mathf.Approximately), too small to be seen.
    /// </summary>
    internal const float OPEN_MARGIN = 0.01f;

    private const float REPORT_INTERVAL_SECONDS = 0.2f;

    private readonly ThrottledPacketSender throttledPacketSender;
    private readonly EntityMetadataManager entityMetadataManager;

    /// <summary>
    ///     Inside the cut that opens the thing on the server's word.
    /// </summary>
    private bool finishing;

    public SealedCuts(ThrottledPacketSender throttledPacketSender, EntityMetadataManager entityMetadataManager)
    {
        this.throttledPacketSender = throttledPacketSender;
        this.entityMetadataManager = entityMetadataManager;
    }

    /// <summary>
    ///     How much of a cut this game applies to its own copy: all of it, except that the copy stays just short of open.
    /// </summary>
    internal static float LocalCut(float openedAmount, float maxAmount, float amount, bool finishing)
    {
        if (finishing)
        {
            return amount;
        }
        return Math.Max(0f, Math.Min(amount, maxAmount - OPEN_MARGIN - openedAmount));
    }

    /// <summary>
    ///     The amount another player's cut brings this game's copy to.
    /// </summary>
    internal static float AmountWithRemoteCut(float openedAmount, float maxAmount, float amount)
    {
        return Math.Max(openedAmount, Math.Min(openedAmount + Math.Max(0f, amount), maxAmount - OPEN_MARGIN));
    }

    /// <summary>
    ///     Called before Sealed.Weld applies a cut of the local player's laser cutter.
    /// </summary>
    public float BeforeCut(Sealed sealedObject, float amount)
    {
        return LocalCut(sealedObject.openedAmount, sealedObject.maxOpenedAmount, amount, finishing);
    }

    /// <summary>
    ///     Called after the local player's laser cutter cut <paramref name="amount" /> into the sealed thing, which is still
    ///     sealed: the server is told, at most every <see cref="REPORT_INTERVAL_SECONDS" />, with the cuts in between added up.
    /// </summary>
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

    /// <summary>
    ///     Another player cut <paramref name="amount" /> into the sealed thing.
    /// </summary>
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
    ///     The server says this player's cut completed the total: the game opens the thing as its own cut would (the door
    ///     or crate's opened event, sounds and the open state sent to the server).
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

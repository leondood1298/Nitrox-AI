using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using static Nitrox.Model.Subnautica.Packets.CreatureEffectPlayed;

namespace NitroxClient.GameLogic;

/// <summary>
///     Creature effects beyond moving and biting, decided on the simulating client and played on every client
///     (<see cref="CreatureEffectPlayed" />): Gasopod pods, Crabsquid EMP blasts, Mesmer hypnosis, Bleeder latches and Crashfish states.
/// </summary>
public sealed class CreatureEffects
{
    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;
    private readonly Bleeders bleeders;

    // Remote players hypnotized by the Mesmers we simulate
    private readonly Dictionary<PullCreatures, NitroxId> hypnotizedByMesmer = [];

    // Remote Mesmers hypnotizing the local player
    private readonly Dictionary<NitroxId, PullCreatures> localHypnosisByMesmer = [];

    private bool applyingReceived;

    public CreatureEffects(IPacketSender packetSender, SimulationOwnership simulationOwnership, Bleeders bleeders)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
        this.bleeders = bleeders;
        simulationOwnership.SimulationChanged += SimulationChanged;
    }

    public bool MayReleaseGas(GasoPod gasoPod) => IsDecidedHere(gasoPod.gameObject, out _);

    // Seeds and sends the random numbers of GasoPod.DropGasPods, so every client makes the same pods
    public Random.State BeginGasRelease(GasoPod gasoPod)
    {
        Random.State previous = Random.state;
        if (!applyingReceived && IsDecidedHere(gasoPod.gameObject, out NitroxId gasoPodId) && gasoPodId != null)
        {
            int seed = Random.Range(int.MinValue, int.MaxValue);
            Random.InitState(seed);
            packetSender.Send(new CreatureEffectPlayed(gasoPodId, CreatureEffect.GAS_PODS_RELEASED, seed, Optional.Empty));
        }
        return previous;
    }

    public void EndGasRelease(Random.State previous)
    {
        if (!applyingReceived)
        {
            Random.state = previous;
        }
    }

    public void EmpBlastCast(EMPAttack empAttack)
    {
        if (!applyingReceived && IsDecidedHere(empAttack.gameObject, out NitroxId creatureId) && creatureId != null)
        {
            packetSender.Send(new CreatureEffectPlayed(creatureId, CreatureEffect.EMP_BLAST_CAST, 0, Optional.Empty));
        }
    }

    // Crash.AttackLastTarget and Crash.Inflate are decided only where the fish's target is known (ProtectCrashHome, Crash.Update)
    public void CrashStateChanged(Crash crash, bool changed, CreatureEffect effect)
    {
        if (changed && !applyingReceived && IsDecidedHere(crash.gameObject, out NitroxId crashId) && crashId != null)
        {
            packetSender.Send(new CreatureEffectPlayed(crashId, effect, 0, Optional.Empty));
        }
    }

    // A copy waits to be told, as its own Inflate also asks for a Detonate (see CrashExplosion)
    public bool MayDetonate(Crash crash)
    {
        if (applyingReceived || !IsDecidedHere(crash.gameObject, out NitroxId crashId))
        {
            return false;
        }
        if (crashId != null)
        {
            packetSender.Send(new CreatureEffectPlayed(crashId, CreatureEffect.CRASH_DETONATED, 0, Optional.Empty));
        }
        return true;
    }

    // PullCreatures.IsValidTarget only accepts the local player: a remote player's body passes the same checks here
    public bool IsValidHypnosisTarget(PullCreatures pullCreatures, GameObject target, bool validForTheGame)
    {
        if (validForTheGame || !target || !target.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier))
        {
            return validForTheGame;
        }
        RemotePlayer remotePlayer = remotePlayerIdentifier.RemotePlayer;
        if (!remotePlayer.CanBeAttacked() || remotePlayer.Vehicle || !remotePlayer.LiveMixin || !remotePlayer.LiveMixin.IsAlive())
        {
            return false;
        }
        float distance = Vector3.Distance(target.transform.position, pullCreatures.transform.position);
        return distance <= pullCreatures.maxDistance && distance >= pullCreatures.minDistance && pullCreatures.LooksAtMe(target);
    }

    /// <summary>
    ///     Called before PullCreatures.currentTarget is set. Every start and end of a hypnosis goes through this setter
    ///     (StartPerform, StopPerform, Evaluate and OnMeleeAttack).
    /// </summary>
    public void HypnosisTargetChanging(PullCreatures pullCreatures, GameObject? newTarget)
    {
        if (applyingReceived)
        {
            return;
        }
        hypnotizedByMesmer.TryGetValue(pullCreatures, out NitroxId? hypnotizedBefore);
        NitroxId? creatureId = null;
        bool decidedHere = pullCreatures && IsDecidedHere(pullCreatures.gameObject, out creatureId) && creatureId != null;
        NitroxId? targetNow = null;
        if (decidedHere && newTarget && newTarget.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier))
        {
            targetNow = remotePlayerIdentifier.RemotePlayer.PlayerContext.PlayerNitroxId;
        }

        (bool end, bool start) = HypnosisRules.Messages(hypnotizedBefore, targetNow);
        if (end)
        {
            hypnotizedByMesmer.Remove(pullCreatures);
            // A client that no longer simulates the Mesmer leaves the end to SimulationChanged
            if (decidedHere)
            {
                packetSender.Send(new CreatureEffectPlayed(creatureId!, CreatureEffect.HYPNOSIS_ENDED, 0, Optional.Of(hypnotizedBefore!)));
            }
        }
        if (start)
        {
            hypnotizedByMesmer[pullCreatures] = targetNow!;
            packetSender.Send(new CreatureEffectPlayed(creatureId!, CreatureEffect.HYPNOSIS_STARTED, 0, Optional.Of(targetNow!)));
        }
    }

    /// <summary>
    ///     The hypnotized player's copy of the Mesmer lets go on any simulation change: the old client can no longer end it, and
    ///     Creature.UpdateBehaviour only stops an action it chose itself. If the Mesmer still wants the player it starts again.
    /// </summary>
    public void SimulationChanged(NitroxId entityId, bool simulatedHere)
    {
        if (localHypnosisByMesmer.TryGetValue(entityId, out PullCreatures? localCopy))
        {
            localHypnosisByMesmer.Remove(entityId);
            LetGo(localCopy);
        }

        foreach (KeyValuePair<PullCreatures, NitroxId> hypnosis in hypnotizedByMesmer.ToList())
        {
            if (!hypnosis.Key || !hypnosis.Key.TryGetNitroxId(out NitroxId mesmerId) || mesmerId != entityId)
            {
                continue;
            }
            if (simulatedHere)
            {
                packetSender.Send(new CreatureEffectPlayed(mesmerId, CreatureEffect.HYPNOSIS_STARTED, 0, Optional.Of(hypnosis.Value)));
            }
            else
            {
                // The new simulating client decides; the player's client let go by itself
                hypnotizedByMesmer.Remove(hypnosis.Key);
                LetGo(hypnosis.Key);
            }
        }
    }

    // The simulating client's message may come late, or not at all if it left
    public void LocalPlayerDied()
    {
        foreach (PullCreatures localCopy in localHypnosisByMesmer.Values.ToList())
        {
            LetGo(localCopy);
        }
        localHypnosisByMesmer.Clear();
    }

    // StopPerform ends the screen effect and sound, the currentTarget setter the pull and slowing
    private void LetGo(PullCreatures? copy)
    {
        if (!copy)
        {
            return;
        }
        Creature creature = copy.creature ? copy.creature : copy.GetComponentInParent<Creature>();
        applyingReceived = true;
        try
        {
            if (copy.isActive && creature)
            {
                copy.StopPerform(creature, Time.time);
            }
            else if (copy.currentTarget)
            {
                copy.currentTarget = null;
            }
        }
        finally
        {
            applyingReceived = false;
        }
    }

    public void Apply(CreatureEffectPlayed packet)
    {
        if (simulationOwnership.HasAnyLockType(packet.CreatureId) || !NitroxEntity.TryGetObjectFrom(packet.CreatureId, out GameObject creatureObject))
        {
            return;
        }
        LiveMixin liveMixin = creatureObject.GetComponent<LiveMixin>();
        if (liveMixin && !liveMixin.IsAlive())
        {
            return;
        }

        applyingReceived = true;
        try
        {
            switch (packet.Effect)
            {
                case CreatureEffect.GAS_PODS_RELEASED:
                    ReleaseGas(creatureObject, packet.Seed);
                    break;
                case CreatureEffect.EMP_BLAST_CAST:
                    EMPAttack empAttack = creatureObject.GetComponentInChildren<EMPAttack>();
                    if (empAttack)
                    {
                        empAttack.CastEMPBlast();
                    }
                    break;
                case CreatureEffect.HYPNOSIS_STARTED:
                case CreatureEffect.HYPNOSIS_ENDED:
                    Hypnotize(creatureObject, packet);
                    break;
                case CreatureEffect.BLEEDER_ATTACHED:
                    if (IsLocalPlayer(packet.TargetId))
                    {
                        bleeders.LatchedOntoLocalPlayer(creatureObject, packet.CreatureId);
                    }
                    break;
                case CreatureEffect.CRASH_ATTACKING:
                    if (creatureObject.TryGetComponent(out Crash attackingCrash))
                    {
                        attackingCrash.AttackLastTarget();
                    }
                    break;
                case CreatureEffect.CRASH_INFLATING:
                    if (creatureObject.TryGetComponent(out Crash inflatingCrash))
                    {
                        inflatingCrash.Inflate();
                    }
                    break;
                case CreatureEffect.CRASH_DETONATED:
                    if (creatureObject.TryGetComponent(out Crash detonatedCrash))
                    {
                        CrashExplosion.ShowOnCopy(detonatedCrash);
                    }
                    break;
            }
        }
        finally
        {
            applyingReceived = false;
        }
    }

    private static void ReleaseGas(GameObject creatureObject, int seed)
    {
        if (!creatureObject.TryGetComponent(out GasoPod gasoPod))
        {
            return;
        }
        Random.State previous = Random.state;
        Random.InitState(seed);
        try
        {
            gasoPod.timeLastGasPodDrop = Time.time;
            gasoPod.DropGasPods();
        }
        finally
        {
            Random.state = previous;
        }
    }

    // With the local player as the copy's target, the game's own start and stop of the hypnosis pull the player and the view
    private void Hypnotize(GameObject creatureObject, CreatureEffectPlayed packet)
    {
        if (!packet.TargetId.HasValue || !Player.main || !Player.main.TryGetNitroxId(out NitroxId localPlayerId) || localPlayerId != packet.TargetId.Value ||
            !creatureObject.TryGetComponent(out Creature creature))
        {
            return;
        }
        PullCreatures pullCreatures = creatureObject.GetComponentInChildren<PullCreatures>();
        if (!pullCreatures)
        {
            return;
        }
        if (packet.Effect == CreatureEffect.HYPNOSIS_STARTED)
        {
            localHypnosisByMesmer[packet.CreatureId] = pullCreatures;
            // Told again after a simulation change: already pulling
            if (pullCreatures.isActive && pullCreatures.currentTarget == Player.main.gameObject)
            {
                return;
            }
            pullCreatures.lastTarget.SetTargetInternal(Player.main.gameObject);
            pullCreatures.StartPerform(creature, Time.time);
        }
        else
        {
            localHypnosisByMesmer.Remove(packet.CreatureId);
            pullCreatures.StopPerform(creature, Time.time);
        }
    }

    private static bool IsLocalPlayer(Optional<NitroxId> playerId)
    {
        return playerId.HasValue && Player.main && Player.main.TryGetNitroxId(out NitroxId localPlayerId) && localPlayerId == playerId.Value;
    }

    private bool IsDecidedHere(GameObject creatureObject, out NitroxId creatureId)
    {
        if (!creatureObject.TryGetNitroxId(out creatureId))
        {
            creatureId = null;
            return true;
        }
        return simulationOwnership.HasAnyLockType(creatureId);
    }
}

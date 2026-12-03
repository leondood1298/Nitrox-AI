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
///     What a creature does beyond moving and biting, decided by the game of the player simulating it and played on every
///     game's copy (<see cref="CreatureEffectPlayed" />):<br />
///     - a Gasopod's pods: every game's copy released its own, when something near it on that game scared it. Only the
///     simulating game decides now, and every game makes the same pods, which hurt whoever is in their gas there<br />
///     - a Crabsquid's EMP blast: it only reached what was on the simulating player's game. Every game casts it now, so it
///     shuts down the vehicle and tools of each player it reaches<br />
///     - a Mesmer's hypnosis: the game only hypnotizes its own player, so a Mesmer hypnotized nobody but its simulating
///     player. It may now pick another player, whose game is told and plays the hypnosis on its copy
/// </summary>
/// <remarks>Also carries a Bleeder latching onto another player (see <see cref="Bleeders" />). Unity-bound.</remarks>
public sealed class CreatureEffects
{
    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;
    private readonly Bleeders bleeders;

    /// <summary>
    ///     On the simulating game: the other player each Mesmer of this game hypnotizes.
    /// </summary>
    private readonly Dictionary<PullCreatures, NitroxId> hypnotizedByMesmer = [];

    /// <summary>
    ///     On the hypnotized player's game: the copies of other games' Mesmers that hypnotize this player.
    /// </summary>
    private readonly Dictionary<NitroxId, PullCreatures> localHypnosisByMesmer = [];

    private bool applyingReceived;

    public CreatureEffects(IPacketSender packetSender, SimulationOwnership simulationOwnership, Bleeders bleeders)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
        this.bleeders = bleeders;
        simulationOwnership.SimulationChanged += SimulationChanged;
    }

    /// <summary>
    ///     Called before GasoPod.Update, which releases pods when the Gasopod is scared.
    /// </summary>
    public bool MayReleaseGas(GasoPod gasoPod) => IsDecidedHere(gasoPod.gameObject, out _);

    /// <summary>
    ///     Called before GasoPod.DropGasPods: seeds the game's random numbers and sends the seed, so every game makes the
    ///     same pods. Returns the random state to put back afterwards.
    /// </summary>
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

    /// <summary>
    ///     Called after GasoPod.DropGasPods. The pods' directions come from the seed, which only holds while they are made.
    /// </summary>
    public void EndGasRelease(Random.State previous)
    {
        if (!applyingReceived)
        {
            Random.state = previous;
        }
    }

    /// <summary>
    ///     Called after EMPAttack.CastEMPBlast.
    /// </summary>
    public void EmpBlastCast(EMPAttack empAttack)
    {
        if (!applyingReceived && IsDecidedHere(empAttack.gameObject, out NitroxId creatureId) && creatureId != null)
        {
            packetSender.Send(new CreatureEffectPlayed(creatureId, CreatureEffect.EMP_BLAST_CAST, 0, Optional.Empty));
        }
    }

    /// <summary>
    ///     Called around Crash.AttackLastTarget and Crash.Inflate: the simulating game tells the others when its Crashfish
    ///     starts attacking or swelling up (both do nothing if already so). Only the simulating game decides them
    ///     (ProtectCrashHome and Crash.Update need the fish's target), so another game's copy stayed resting and silent.
    /// </summary>
    public void CrashStateChanged(Crash crash, bool changed, CreatureEffect effect)
    {
        if (changed && !applyingReceived && IsDecidedHere(crash.gameObject, out NitroxId crashId) && crashId != null)
        {
            packetSender.Send(new CreatureEffectPlayed(crashId, effect, 0, Optional.Empty));
        }
    }

    /// <summary>
    ///     Called before Crash.Detonate. The simulating game explodes as the game does, hurting its own player and what it
    ///     holds, and tells the others; a copy waits to be told (its own Inflate also asks for a Detonate), then shows the
    ///     explosion and hurts its own player only (see <see cref="CrashExplosion" />).
    /// </summary>
    /// <returns>Whether the game's Detonate runs.</returns>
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

    /// <summary>
    ///     Called after PullCreatures.IsValidTarget, which only lets the game's own player be hypnotized: another player's
    ///     body passes the same checks.
    /// </summary>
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
    ///     Called before PullCreatures.currentTarget is set, on every game: on the simulating game, tells the player taken
    ///     or let go. Every end of the game's hypnosis goes through this setter: StartPerform sets the target, and
    ///     StopPerform, Evaluate (the target no longer valid: out of reach, looked away, dead, gone) and OnMeleeAttack clear
    ///     it. Watching StopPerform alone missed the end whenever Evaluate had cleared the target first, and the other player
    ///     stayed hypnotized.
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
            // A game that no longer simulates the Mesmer leaves the end to SimulationChanged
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
    ///     Who simulates a creature changed (told to every game). On the hypnotized player's game, the Mesmer's copy lets go
    ///     at once, whichever game simulates it now: a game that left or lost the Mesmer can no longer end it, and when this
    ///     game takes it over, the hypnosis its copy plays was started by a message and not by the game's own choice of
    ///     action, so the game would never stop it (Creature.UpdateBehaviour only stops the action it chose itself; the
    ///     screen effect stayed on for good). Should the Mesmer still want this player, the game's own choice starts it
    ///     again. The game that loses the Mesmer lets go of the other player on its copy too; the game that keeps it tells
    ///     again whom it holds.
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
                // The new simulating game decides; the player's game let go by itself
                hypnotizedByMesmer.Remove(hypnosis.Key);
                LetGo(hypnosis.Key);
            }
        }
    }

    /// <summary>
    ///     The local player died: the copies of other games' Mesmers let go of them (their own game would have seen it
    ///     too, but its message may come late or not at all if it left).
    /// </summary>
    public void LocalPlayerDied()
    {
        foreach (PullCreatures localCopy in localHypnosisByMesmer.Values.ToList())
        {
            LetGo(localCopy);
        }
        localHypnosisByMesmer.Clear();
    }

    /// <summary>
    ///     Ends a Mesmer copy's hypnosis without telling anyone: the target's pull and slowing (the currentTarget setter)
    ///     and the screen effect and sound (StopPerform). A target set without the action running (isActive false) is
    ///     cleared too.
    /// </summary>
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

    /// <summary>
    ///     On the hypnotized player's game, its copy's target is this player (its aim is sent with the rest): the game's
    ///     own start and stop of the hypnosis then pull this player and its view.
    /// </summary>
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
            // Told again (its simulating game changed to the same one): already pulling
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

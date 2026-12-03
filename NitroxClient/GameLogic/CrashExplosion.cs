using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Crashfish's explosion. Only the simulating game explodes as the game does (Crash.Detonate): its
///     DamageSystem.RadiusDamage hurts its own player and whatever it holds, and its hit on another player's body is reported
///     to that player (<see cref="CreatureAttacksOnPlayers.BeginExplosion" />), on a vehicle, Cyclops or creature another
///     game simulates to that game (<see cref="CreatureHealthManager" />). Every other game only shows it on its copy, which
///     hurts nothing: each player in reach is hurt once, from where the explosion really was. The fish itself dies in the
///     simulating game, which removes it everywhere.
/// </summary>
/// <remarks>
///     Left alone, each other game's copy hurts its own player from where its copy is, a moment behind the simulating
///     game's fish and only if the explosion's message finds the copy alive, so a player close by can lose nothing.
/// </remarks>
public static class CrashExplosion
{
    /// <summary>
    ///     Whether the game's own explosion (Crash.Detonate) is an attack only this game deals: it runs only in the simulating game
    ///     (<see cref="CreatureEffects.MayDetonate" />). A fish without an id explodes in every game and keeps its hits local.
    /// </summary>
    public static bool IsAttackOfThisGame(bool detonatesHere, bool hasId) => detonatesHere && hasId;

    public static void ShowOnCopy(Crash crash)
    {
        // The copy follows the simulating game a moment behind: the explosion is where that game last had the fish
        Transform crashTransform = crash.transform;
        if (crash.TryGetComponent(out RemotelyControlled remotelyControlled) && remotelyControlled.LastReceivedPosition.HasValue)
        {
            crashTransform.position = remotelyControlled.LastReceivedPosition.Value;
        }
        Vector3 position = crashTransform.position;

        if (crash.detonateParticlePrefab)
        {
            Utils.PlayOneShotPS(crash.detonateParticlePrefab, position, crashTransform.rotation, null);
        }
        if (DayNightCycle.main)
        {
            // As RadiusDamage does: pushes what this game's physics moves
            WorldForces.AddExplosion(position, DayNightCycle.main.timePassed, crash.maxDamage / 10f, crash.detonateRadius);
        }

        // Gone from sight until the simulating game's removal arrives
        foreach (Renderer renderer in crash.GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = false;
        }
    }
}

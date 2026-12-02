using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Crashfish's explosion on the copy of a game that does not simulate the fish (<see cref="CreatureEffects" />). The
///     simulating game's Crash.Detonate hurts its own player and whatever it holds (DamageSystem.RadiusDamage), but another
///     player's body cannot be hurt there; every other game therefore shows the explosion and hurts its own player with it,
///     the way the game would. Nothing else is hurt here, so that a creature or vehicle is hurt once, by the game that
///     holds it. The fish itself dies in the simulating game, which removes it everywhere.
/// </summary>
/// <remarks>Unity-bound but for <see cref="DamageAt" />.</remarks>
public static class CrashExplosion
{
    /// <summary>
    ///     DamageSystem.RadiusDamage: full damage at the centre, none at the edge of the radius.
    /// </summary>
    public static float DamageAt(float maxDamage, float radius, float distance)
    {
        if (radius <= 0f)
        {
            return 0f;
        }
        return maxDamage * Mathf.Max(0f, (radius - distance) / radius);
    }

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
        HurtLocalPlayer(crash, position);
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

    private static void HurtLocalPlayer(Crash crash, Vector3 position)
    {
        Player player = Player.main;
        if (!player || !player.liveMixin)
        {
            return;
        }
        // The same search as DamageSystem.RadiusDamage, which only reaches the player when one of their colliders is in range
        // (not inside a vehicle, whose own colliders are what it finds)
        foreach (Collider collider in Physics.OverlapSphere(position, crash.detonateRadius))
        {
            if (!collider || collider.gameObject == crash.gameObject || Utils.FindAncestorWithComponent<LiveMixin>(collider.gameObject) != player.liveMixin)
            {
                continue;
            }
            float distance = Vector3.Distance(position, player.liveMixin.transform.position);
            player.liveMixin.TakeDamage(DamageAt(crash.maxDamage, crash.detonateRadius, distance), position, DamageType.Explosive);
            return;
        }
    }
}

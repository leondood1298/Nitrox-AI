using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A Crashfish explodes (Crash.Detonate) only on the simulating client, whose hits on remote players and entities are
///     reported to them, so each player in reach is hurt once. The other clients only show it on their copy.
/// </summary>
public static class CrashExplosion
{
    // A fish without an id explodes on every client and keeps its hits local
    public static bool IsAttackOfThisGame(bool detonatesHere, bool hasId) => detonatesHere && hasId;

    public static void ShowOnCopy(Crash crash)
    {
        // The copy lags behind: explode where the simulating client last had the fish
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
            // As RadiusDamage does: pushes what the local physics moves
            WorldForces.AddExplosion(position, DayNightCycle.main.timePassed, crash.maxDamage / 10f, crash.detonateRadius);
        }

        // Hidden until the simulating client's removal arrives
        foreach (Renderer renderer in crash.GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = false;
        }
    }
}

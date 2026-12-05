using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     PrisonPredatorSwimToPlayer only looks at the local player; the aquarium predators go for the nearest player instead,
///     kept in the creature's <see cref="LastTarget" /> so it is sent with the rest of its aim.
/// </summary>
public sealed class PrisonPredators
{
    public float Evaluate(PrisonPredatorSwimToPlayer action, Creature creature, float time)
    {
        if (time < action.timeStopSwim + action.pauseInterval || time < action.timeStartSwim + action.maxDuration || EcoRegionManager.main == null)
        {
            return 0f;
        }
        if (!creature.TryGetComponent(out LastTarget lastTarget))
        {
            Log.WarnOnce($"[{nameof(PrisonPredators)}] {creature.name} has no LastTarget to keep the player it swims at");
            return 0f;
        }

        // Distance and sight filter the players, so that the nearest one failing them does not hide another who passes
        IEcoTarget ecoTarget = EcoRegionManager.main.FindNearestTarget(RemotePlayer.PLAYER_ECO_TARGET_TYPE, action.transform.position,
                                                                       candidate => CanSwimTo(action, creature, candidate), 2);
        GameObject target = ecoTarget != null ? ecoTarget.GetGameObject() : null;
        if (!target)
        {
            return 0f;
        }

        lastTarget.SetLockedTarget(target);
        return action.GetEvaluatePriority();
    }

    public void Perform(PrisonPredatorSwimToPlayer action, Creature creature, float time)
    {
        if (!creature.TryGetComponent(out LastTarget lastTarget) || !lastTarget.target)
        {
            return;
        }
        if (time > action.timeNextSwim)
        {
            action.timeNextSwim = time + action.swimInterval;
            Transform targetTransform = lastTarget.target.transform;
            // The game faces it away from the local player's camera; the direction to the target works for anyone
            Vector3 direction = (targetTransform.position - action.transform.position).normalized;
            action.swimBehaviour.SwimTo(targetTransform.position, direction, action.swimVelocity);
        }
        lastTarget.UnlockTarget();
    }

    // The checks PrisonPredatorSwimToPlayer.Evaluate makes on the local player.
    private static bool CanSwimTo(PrisonPredatorSwimToPlayer action, Creature creature, IEcoTarget ecoTarget)
    {
        GameObject target = ecoTarget.GetGameObject();
        if (!target || !CanBeAttacked(target))
        {
            return false;
        }
        float distance = Vector3.Distance(target.transform.position, action.transform.position);
        return distance <= action.maxDistance && distance >= action.minDistance && creature.GetCanSeeObject(target);
    }

    private static bool CanBeAttacked(GameObject target)
    {
        if (Player.main && target == Player.main.gameObject)
        {
            return Player.main.CanBeAttacked();
        }
        return !target.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) || remotePlayerIdentifier.RemotePlayer.CanBeAttacked();
    }
}

using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using static Nitrox.Model.Subnautica.Packets.EntityTransformUpdates;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class EntityTransformUpdatesProcessor(SimulationOwnership simulationOwnership, MissingEntities missingEntities, Entities entities)
    : IClientPacketProcessor<EntityTransformUpdates>
{
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly MissingEntities missingEntities = missingEntities;
    private readonly Entities entities = entities;

    public Task Process(ClientProcessorContext context, EntityTransformUpdates packet)
    {
        bool mayAskForMissing = Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted && !entities.SpawningEntities;
        foreach (EntityTransformUpdate update in packet.Updates)
        {
            if (!NitroxEntity.TryGetObjectFrom(update.Id, out GameObject gameObject))
            {
                missingEntities.MovedWithoutObject(update.Id, Time.time, mayAskForMissing);
                continue;
            }
            missingEntities.Found(update.Id);
            // We will cancel any position update attempt at one of our locked entities
            if (simulationOwnership.HasAnyLockType(update.Id))
            {
                continue;
            }

            // A place that is not a number breaks the object's colliders for good (Unity's transform matrix turns NaN).
            if (!update.Position.IsFinite() || !update.Rotation.IsFinite())
            {
                continue;
            }

            // Spline updates are only meant for living creatures, but the simulating player can still send some before learning
            // that we killed it or that it turned into something else with the same id (e.g. a cooked fish)
            if (update is SplineTransformUpdate && !CanFollowSpline(gameObject))
            {
                continue;
            }

            RemotelyControlled remotelyControlled = RemotelyControlled.Ensure(gameObject);

            Vector3 position = update.Position.ToUnity();
            Quaternion rotation = update.Rotation.ToUnity();

            if (update is SplineTransformUpdate splineUpdate)
            {
                remotelyControlled.UpdateKnownSplineUser(position, rotation, splineUpdate.DestinationPosition.ToUnity(), splineUpdate.DestinationDirection.ToUnity(), splineUpdate.Velocity);
            }
            else
            {
                remotelyControlled.UpdateOrientation(position, rotation);
            }
        }
        return Task.CompletedTask;
    }

    private static bool CanFollowSpline(GameObject gameObject)
    {
        if (!gameObject.GetComponent<SwimBehaviour>() && !gameObject.GetComponent<WalkBehaviour>())
        {
            return false;
        }

        return !gameObject.TryGetComponent(out CreatureDeath creatureDeath) || !creatureDeath.liveMixin || creatureDeath.liveMixin.IsAlive();
    }
}

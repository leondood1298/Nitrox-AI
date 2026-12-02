using System.Collections.Generic;
using NitroxClient.GameLogic;
using NitroxClient.Unity.Smoothing;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

public class RemotelyControlled : MonoBehaviour
{
    protected SmoothVector smoothPosition;
    protected SmoothRotation smoothRotation;

    private SwimBehaviour swimBehaviour;
    protected Rigidbody rigidbody;
    private WorldForces worldForces;

    private bool disabledWorldForces;

    /// <summary>
    ///     The interpolation the body had before it was moved for another player. Interpolation only suits a body that
    ///     physics moves: a kinematic body moved through its transform, as an item a Stalker carries in its mouth, is put
    ///     back where physics last had it every frame, and so stays behind its parent.
    /// </summary>
    private RigidbodyInterpolation originalInterpolation;

    /// <summary>
    ///     The swim behaviours of remotely controlled creatures. Asked every frame for every creature around
    ///     (SwimBehaviour.ManagedUpdate), where a set is far cheaper than looking for this component each time.
    /// </summary>
    private static readonly HashSet<SwimBehaviour> controlledSwimBehaviours = [];

    /// <summary>
    ///     Where the simulating game last said the entity is, ahead of where it is shown while it gets there. Null until told.
    /// </summary>
    public Vector3? LastReceivedPosition { get; private set; }

    /// <summary>Whether the creature with <paramref name="swimBehaviour" /> is moved by the game that simulates it.</summary>
    public static bool Controls(SwimBehaviour swimBehaviour) => controlledSwimBehaviours.Contains(swimBehaviour);

    public void Awake()
    {
        swimBehaviour = gameObject.GetComponent<SwimBehaviour>();
        if (swimBehaviour)
        {
            controlledSwimBehaviours.Add(swimBehaviour);
        }
        rigidbody = gameObject.GetComponent<Rigidbody>();
        worldForces = gameObject.GetComponent<WorldForces>();

        bool followsSpline = swimBehaviour && swimBehaviour.enabled;
        if (rigidbody)
        {
            originalInterpolation = rigidbody.interpolation;
            rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            if (followsSpline)
            {
                rigidbody.isKinematic = false;
            }
        }

        // - non spline entities generally are dropped items/utility (like a flare or a pipe surface floater)
        // we don't want the environment to interfere with their movement since the simulating player is already broadcasting movement
        // that was affected by those interactions
        // - spline entities (Creatures) follow movements based on the local game's calculations so they need to be affected by gravity
        // to not stay blocked in the air (for leviathans and other fishes jumping out of the water)
        // NB: WorldForces is responsible for applying gravity, currents, explosions
        if (worldForces && !followsSpline)
        {
            disabledWorldForces = worldForces.enabled;
            worldForces.enabled = false;
        }

        smoothPosition = new(transform.position);
        smoothRotation = new(transform.rotation);
    }

    public void FixedUpdate()
    {
        if (swimBehaviour && swimBehaviour.enabled)
        {
            return;
        }

        smoothPosition.FixedUpdate();
        smoothRotation.FixedUpdate();

        if (rigidbody)
        {
            if (rigidbody.isKinematic)
            {
                rigidbody.isKinematic = false;
            }
            rigidbody.velocity = MovementHelper.GetCorrectedVelocity(smoothPosition.Current, Vector3.zero, transform.position, EntityPositionBroadcaster.BROADCAST_INTERVAL);
            rigidbody.angularVelocity = MovementHelper.GetCorrectedAngularVelocity(smoothRotation.Current, Vector3.zero, transform.rotation, EntityPositionBroadcaster.BROADCAST_INTERVAL);
        }
        else
        {
            transform.position = smoothPosition.Current;
            transform.rotation = smoothRotation.Current;
        }
    }

    public void OnDestroy()
    {
        // By reference: the swim behaviour may be destroyed first, and a destroyed Unity object still hashes the same
        if (!ReferenceEquals(swimBehaviour, null))
        {
            controlledSwimBehaviours.Remove(swimBehaviour);
        }
        // there might be other instances calling worldForces.enabled = false during its lifetime but we can't really detect those easily
        // so we just hope nothing major breaks
        if (worldForces && disabledWorldForces)
        {
            worldForces.enabled = true;
        }
        // This runs at the end of the frame in which this game took the entity over, after a Stalker of this game may
        // already have put it in its mouth (kinematic): as the game's own UWE.Utils.SetIsKinematicAndUpdateInterpolation
        // does, a kinematic body gets no interpolation.
        if (rigidbody)
        {
            rigidbody.interpolation = rigidbody.isKinematic ? RigidbodyInterpolation.None : originalInterpolation;
        }
    }

    public void UpdateOrientation(Vector3 position, Quaternion rotation)
    {
        // ensures the object has fully spawned
        if (!gameObject.activeSelf)
        {
            return;
        }

        LastReceivedPosition = position;
        float velocity = rigidbody ? rigidbody.velocity.magnitude : 0f;
        float teleportThreshold = MovementHelper.GetTeleportThreshold(velocity);
        bool teleported = MovementHelper.TeleportIfTooFar(transform, rigidbody, position, rotation, teleportThreshold);

        if (swimBehaviour && swimBehaviour.enabled)
        {
            swimBehaviour.SwimTo(position, 3f);

            smoothPosition.Current = transform.position;
            smoothRotation.Current = transform.rotation;
        }
        else if (teleported)
        {
            smoothPosition.Current = position;
            smoothRotation.Current = rotation;
        }

        // Entities can lose their swimBehavior (such as if they get killed).  Keep these up-to-date incase that happens.
        smoothPosition.Target = position;
        smoothRotation.Target = rotation;
    }

    public void UpdateKnownSplineUser(Vector3 remotePosition, Quaternion remoteRotation, Vector3 destinationPosition, Vector3 destinationDirection, float velocity)
    {
        // ensures the object has fully spawned
        if (!gameObject.activeSelf)
        {
            return;
        }

        LastReceivedPosition = remotePosition;
        float teleportThreshold = MovementHelper.GetTeleportThreshold(velocity);
        bool teleported = MovementHelper.TeleportIfTooFar(transform, rigidbody, remotePosition, remoteRotation, teleportThreshold);

        // SwimBehaviour and WalkBehaviour will act the exact same
        if (swimBehaviour && swimBehaviour.enabled)
        {
            float adjustedVelocity = velocity;

            if (!teleported)
            {
                float distance = Vector3.Distance(remotePosition, destinationPosition);

                // avoid too short paths
                if (distance > 0.1f)
                {
                    float localDistance = Vector3.Distance(transform.position, destinationPosition);

                    adjustedVelocity *= localDistance / distance;

                    adjustedVelocity = Mathf.Clamp(adjustedVelocity, velocity * 0.5f, velocity * 1.5f);
                }
            }

            // Adjust the target data and velocity
            swimBehaviour.originalTargetPosition = destinationPosition;
            swimBehaviour.originalTargetDirection = destinationDirection;
            swimBehaviour.originalVelocity = adjustedVelocity;

            // Trigger either SwimBehaviour.GoToInternal or WalkBehaviour.GoToInternal so they use their own way to pass the data to the SplineFollowing
            swimBehaviour.GoToInternal(destinationPosition, destinationDirection, adjustedVelocity);
        }
    }

    public static RemotelyControlled Ensure(GameObject gameObject)
    {
        if (gameObject.TryGetComponent(out RemotelyControlled remotelyControlled))
        {
            return remotelyControlled;
        }
        if (gameObject.GetComponent<PipeSurfaceFloater>())
        {
            return gameObject.AddComponent<RemotelyControlledPipeFloater>();
        }
        return gameObject.AddComponent<RemotelyControlled>();
    }
}

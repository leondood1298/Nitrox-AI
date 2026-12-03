using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Settings;
using NitroxClient.MonoBehaviours.Cyclops;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

public abstract class MovementReplicator : MonoBehaviour
{
    public const float INTERPOLATION_TIME = 4 * MovementBroadcaster.BROADCAST_PERIOD;
    public const float SNAPSHOT_EXPIRATION_TIME = 5f * INTERPOLATION_TIME;

    private TimeManager timeManager;

    private readonly ExpandableRingBuffer<Snapshot> buffer = [];
    /// <summary>
    /// To ensure a smooth experience, we need a max allowed latency value which should top the incoming latencies at all times.
    /// Big increments and any decrements of this value will likely cause stutter, so we try to avoid changing this value too much.
    /// But it is required that after a lag spike, we eventually lower down that value, which is done periodically <see cref="NitroxPrefs.LatencyUpdatePeriod"/>.
    /// </summary>
    public float MaxAllowedLatency;

    private float latestLatencyBumpTime;
    private float maxLatencyDetectedRecently;

    /// <summary>
    /// When encountering a latency bump, we must expect worse happening right after, so we add this margin to our new <see cref="MaxAllowedLatency"/>.
    /// After each periodical latency update (<see cref="LatencyUpdatePeriod"/>), we only want to lower the latency if it's way smaller than the current variable latency.
    /// The safety threshold is defined by this value.
    /// </summary>
    private float SafetyLatencyMargin => NitroxPrefs.SafetyLatencyMargin.Value;

    private float LatencyUpdatePeriod => NitroxPrefs.LatencyUpdatePeriod.Value;

    private Rigidbody rigidbody;
    public NitroxId objectId { get; private set; }

    /// <summary>
    /// Used time must be based on real time to avoid effects from time changes/speed.
    /// </summary>
    private float RealTime => (float)timeManager.RealTimeElapsed;

    public void Awake()
    {
        timeManager = this.Resolve<TimeManager>();
    }

    /// <summary>
    ///     The last movement received, kept after its snapshot has been used or has expired.
    /// </summary>
    private MovementData latestReceived;

    /// <summary>
    ///     Puts the object at the last place its simulating player sent, for a game that takes the simulation over.
    /// </summary>
    public void MoveToLatestReceived()
    {
        if (latestReceived != null)
        {
            SetCoordinates(latestReceived.Position.ToUnity(), latestReceived.Rotation.ToUnity());
        }
    }

    public void AddSnapshot(MovementData movementData, float snapshotRealTime)
    {
        latestReceived = movementData;
        float realTime = RealTime;
        float latency = realTime - snapshotRealTime;


        RecalculateMaxAllowedLatency(latency, realTime);

        float occurrenceTime = snapshotRealTime + INTERPOLATION_TIME + MaxAllowedLatency;

        // Cleaning any previous value change that would occur later than the newly received snapshot
        while (!buffer.IsEmpty())
        {
            if (buffer.Last.IsSnapshotNewer(occurrenceTime))
            {
                buffer.RemoveLast();
            }
            else
            {
                break;
            }
        }

        buffer.Add(new Snapshot(movementData, occurrenceTime));
    }

    private void RecalculateMaxAllowedLatency(float latency, float realTime)
    {
        if (latency > MaxAllowedLatency)
        {
            MaxAllowedLatency = latency + SafetyLatencyMargin;
            latestLatencyBumpTime = realTime;
            maxLatencyDetectedRecently = 0;
            return;
        }

        maxLatencyDetectedRecently = Mathf.Max(latency, maxLatencyDetectedRecently);

        if (realTime - latestLatencyBumpTime < LatencyUpdatePeriod)
        {
            return;
        }

        if (maxLatencyDetectedRecently < MaxAllowedLatency - 2 * SafetyLatencyMargin)
        {
            MaxAllowedLatency = maxLatencyDetectedRecently + SafetyLatencyMargin; // regular gameplay latency variation
        }
        latestLatencyBumpTime = realTime;
        maxLatencyDetectedRecently = 0;
    }

    public void ClearBuffer() => buffer.Clear();

    public void Start()
    {
        if (!gameObject.TryGetNitroxId(out NitroxId _objectId))
        {
            Log.Error($"Can't start a {nameof(MovementReplicator)} on {name} because it doesn't have an attached: {nameof(NitroxEntity)}");
            Destroy(this);
            return;
        }
        objectId = _objectId;

        rigidbody = GetComponent<Rigidbody>();
        if (gameObject.TryGetComponent(out NitroxCyclops nitroxCyclops))
        {
            nitroxCyclops.SetReceiving();
        }
        else
        {
            if (gameObject.TryGetComponent(out WorldForces worldForces))
            {
                worldForces.enabled = false;
            }
            rigidbody.isKinematic = false;
        }

        MovementBroadcaster.RegisterReplicator(this);
    }

    public void OnDestroy()
    {
        if (gameObject.TryGetComponent(out NitroxCyclops nitroxCyclops))
        {
            nitroxCyclops.SetBroadcasting();
        }
        else
        {
            if (gameObject.TryGetComponent(out WorldForces worldForces))
            {
                worldForces.enabled = true;
            }
        }

        MovementBroadcaster.UnregisterReplicator(this);
    }

    public void Update()
    {
        switch (Step(buffer, RealTime, out Snapshot from, out Snapshot to, out float t))
        {
            case StepResult.INTERPOLATE:
                Vector3 position = Vector3.Lerp(from.Data.Position.ToUnity(), to.Data.Position.ToUnity(), t);
                Quaternion rotation = Quaternion.Lerp(from.Data.Rotation.ToUnity(), to.Data.Rotation.ToUnity(), t);
                SetCoordinates(position, rotation);
                ApplyNewMovementData(to.Data);
                break;
            case StepResult.REST:
                SetCoordinates(from.Data.Position.ToUnity(), from.Data.Rotation.ToUnity());
                ApplyNewMovementData(from.Data);
                break;
        }

        // TODO: fix remote players being able to go through the object (ex: cyclops)
    }

    internal enum StepResult
    {
        NOTHING,
        INTERPOLATE,
        /// <summary>The copy is put exactly at the snapshot given as <c>from</c>.</summary>
        REST
    }

    /// <summary>
    ///     Decides what the copy does this frame. A copy always ends exactly at the last place received: when the last
    ///     snapshot is due and no newer one follows (the holder's vehicle came to rest, or froze in mid-fall and sends
    ///     nothing more), or when the last one expires unused after a long frame. Waiting for a second snapshot to
    ///     interpolate towards left the copy where the previous interpolation ended, metres short of a falling vehicle,
    ///     until the holder's next safety broadcast.
    /// </summary>
    internal static StepResult Step(ExpandableRingBuffer<Snapshot> buffer, float realTime, out Snapshot from, out Snapshot to, out float t)
    {
        from = default;
        to = default;
        t = 0f;
        if (buffer.IsEmpty())
        {
            return StepResult.NOTHING;
        }

        // Sorting out expired nodes; the last one is the place to end at
        while (!buffer.IsEmpty() && buffer.First.IsExpired(realTime))
        {
            if (buffer.Count == 1)
            {
                from = buffer.First;
                buffer.RemoveFirst();
                return StepResult.REST;
            }
            buffer.RemoveFirst();
        }

        // Current node is not useable yet
        if (buffer.First.IsSnapshotNewer(realTime))
        {
            return StepResult.NOTHING;
        }

        // Purging the next nodes if they should have already happened
        while (buffer.Count > 1)
        {
            if (!buffer[1].IsSnapshotNewer(realTime))
            {
                buffer.RemoveFirst();
            }
            else
            {
                break;
            }
        }

        // Nothing newer to interpolate towards: stay exactly at the last place received
        if (buffer.Count < 2)
        {
            from = buffer.First;
            return StepResult.REST;
        }

        from = buffer.First;
        to = buffer[1];
        t = (realTime - from.Time) / (to.Time - from.Time);
        return StepResult.INTERPOLATE;
    }

    public abstract void ApplyNewMovementData(MovementData newMovementData);

    public virtual void SetCoordinates(Vector3 position, Quaternion rotation)
    {
        transform.position = position;
        transform.rotation = rotation;
    }

    public record struct Snapshot(MovementData Data, float Time)
    {
        public bool IsSnapshotNewer(float comparedTime) => comparedTime < Time;

        public bool IsExpired(float comparedTime) => comparedTime > Time + SNAPSHOT_EXPIRATION_TIME;
    }

    public static MovementReplicator AddReplicatorToObject(GameObject gameObject)
    {
        if (gameObject.GetComponent<SeaMoth>())
        {
            return gameObject.AddComponent<SeamothMovementReplicator>();
        }
        if (gameObject.GetComponent<Exosuit>())
        {
            return gameObject.AddComponent<ExosuitMovementReplicator>();
        }
        if (gameObject.GetComponent<SubControl>())
        {
            return gameObject.AddComponent<CyclopsMovementReplicator>();
        }
        return gameObject.AddComponent<MovementReplicator>();
    }
}

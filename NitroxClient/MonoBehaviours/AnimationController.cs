using System;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

// Shouldn't this class be named after the armscontroller?
public class AnimationController : MonoBehaviour
{
    private const float SMOOTHING_SPEED = 4f;

    private const float MINIMUM_SWITCH_ON_SECONDS = 0.1f;

    private static readonly int VIEW_TURN = Animator.StringToHash("view_turn");

    private readonly AnimatorPulseHold switchHold = new(MINIMUM_SWITCH_ON_SECONDS);
    private Animator animator;
    private float previousYaw;
    private float turnDampTime;

    public bool UpdatePlayerAnimations { get; set; } = true;
    public Quaternion AimingRotation { get; set; }
    public Vector3 Velocity { get; set; }

    // Used instead of Velocity inside a Cyclops, where the speed has to fall to zero when packets stop
    public Func<Vector3>? VelocityProvider { get; set; }

    public Quaternion BodyRotation { get; set; }

    private Vector3 smoothedVelocity = Vector3.zero;
    private float smoothViewPitch;
    private Transform? lookTarget;
    private Vector3 lookTargetOffset;

    public void Awake()
    {
        animator = GetComponent<Animator>();
        if (TryGetComponent(out ArmsController arms))
        {
            turnDampTime = arms.turnAnimationDampTime;
        }
        previousYaw = transform.eulerAngles.y;

        this["is_underwater"] = true;
        ApplyCinematicsEnabled();
    }

    // ArmsController.Update sets this every frame for the local player only
    public void ApplyCinematicsEnabled()
    {
        SafeAnimator.SetBool(animator, "cinematics_enabled", !GameOptions.GetVrAnimationMode());
    }

    public void FixedUpdate()
    {
        if (UpdatePlayerAnimations)
        {
            Vector3 velocity = VelocityProvider != null ? VelocityProvider() : Velocity;
            Vector3 rotationCorrectedVelocity = transform.rotation.GetInverse() * velocity;

            smoothedVelocity = UWE.Utils.SlerpVector(smoothedVelocity, rotationCorrectedVelocity, Vector3.Normalize(rotationCorrectedVelocity - smoothedVelocity) * (SMOOTHING_SPEED * Time.fixedDeltaTime));

            animator.SetFloat("move_speed", smoothedVelocity.magnitude);
            animator.SetFloat("move_speed_x", smoothedVelocity.x);
            animator.SetFloat("move_speed_y", smoothedVelocity.y);
            animator.SetFloat("move_speed_z", smoothedVelocity.z);

            float viewPitch = AimingRotation.eulerAngles.x;
            if (viewPitch > 180f)
            {
                viewPitch -= 360f;
            }

            viewPitch = -viewPitch;
            smoothViewPitch = Mathf.Lerp(smoothViewPitch, viewPitch, 4f * Time.fixedDeltaTime);
            animator.SetFloat("view_pitch", smoothViewPitch);
        }
    }

	public bool this[string name]
	{
		get => animator.GetBool(name);
		set => animator.SetBool(name, value);
	}

    public void SetBoolIfPresent(string name, bool value)
    {
        SafeAnimator.SetBool(animator, name, value);
    }

	internal void SetFloat(string name, float value)
	{
		animator.SetFloat(name, value);
	}

	internal void SetFloat(int id, float value)
	{
		animator.SetFloat(id, value);
	}

    public void Update()
    {
        foreach (string parameter in switchHold.TakeDue(Time.time))
        {
            animator.SetBool(parameter, false);
        }
        UpdateViewTurn();
        UpdateLookTarget();
    }

    /// <summary>
    ///     What the arms' AimIK aims a held tool at, placed in front of this player's eyes like the local camera's look target.
    /// </summary>
    public void SetLookTarget(Transform lookTarget, Vector3 offsetFromEyes)
    {
        this.lookTarget = lookTarget;
        lookTargetOffset = offsetFromEyes;
        UpdateLookTarget();
    }

    private void UpdateLookTarget()
    {
        if (!lookTarget)
        {
            return;
        }
        // The camera pivots on the player's origin with the animation's view_pitch
        Quaternion view = transform.rotation * Quaternion.Euler(-smoothViewPitch, 0f, 0f);
        lookTarget.position = transform.position + view * lookTargetOffset;
    }

    // As ArmsController.SetPlayerSpeedParameters, from how fast this body turns
    private void UpdateViewTurn()
    {
        float deltaTime = Time.deltaTime;
        float yaw = transform.eulerAngles.y;
        if (UpdatePlayerAnimations && deltaTime > 0)
        {
            float turnSpeed = Mathf.DeltaAngle(previousYaw, yaw) / deltaTime;
            animator.SetFloat(VIEW_TURN, turnSpeed, turnDampTime, deltaTime);
        }
        previousYaw = yaw;
    }

    /// <summary>
    ///     A switch the remote client may only have on for a frame (a tool swing) is kept on long enough for the animator to act on it.
    /// </summary>
    public void SetSwitch(string name, bool value)
    {
        if (switchHold.Request(name, value, Time.time))
        {
            animator.SetBool(name, value);
        }
    }

    public void SetTrigger(string name)
    {
        animator.SetTrigger(name);
    }

	public void Reset()
	{
        switchHold.Clear();
		animator.Rebind();
		animator.Update(0f);
        ApplyCinematicsEnabled();
	}
}

using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using NitroxClient.GameLogic.HUD;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.Cyclops;
using NitroxClient.MonoBehaviours.Gui.HUD;
using NitroxClient.MonoBehaviours.Vehicles;
using Nitrox.Model.GameLogic.FMOD;
using RootMotion.FinalIK;
using Nitrox.Model.GameLogic.PlayerAnimation;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.MultiplayerSession;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic;

public class RemotePlayer : INitroxPlayer
{
    /// <summary>
    /// Marks <see cref="Player.mainObject"/> and every <see cref="Body"/> so they can be precisely queried (e.g. by sea dragons).
    /// The value (5050) is determined arbitrarily and should not be used already.
    /// </summary>
    public const EcoTargetType PLAYER_ECO_TARGET_TYPE = (EcoTargetType)5050;

    private static readonly int animatorPlayerIn = Animator.StringToHash("player_in");

    /// <summary>
    ///     How long the game waits after closing the PDA before it removes it from the player's hand (see <c>PDA.Close</c>).
    /// </summary>
    private const float PDA_LOWERING_SECONDS = 0.3f;

    /// <summary>
    ///     Where the game's look target rests in front of the camera (<c>Player/camPivot/camRoot/camOffset/LookTarget</c>).
    /// </summary>
    private static readonly Vector3 DEFAULT_LOOK_TARGET_OFFSET = new(0f, 0f, 4f);

    /// <summary>
    ///     Longer than a draw or put-away animation.
    /// </summary>
    private const float ARMS_LOG_DELAY_SECONDS = 1f;

    /// <summary>
    ///     The slot and time of <c>Player.StartHideGlovesFor(12)</c> in <c>Player.TriggerInfectionRevealAsync</c>.
    /// </summary>
    private const string GLOVES_SLOT = "Gloves";

    private const float INFECTION_REVEAL_GLOVES_HIDDEN_SECONDS = 12f;

    private readonly CyclopsWalkVelocity cyclopsWalk = new();
    private GameObject? bodyPrototype;

    /// <summary>
    ///     As last told (the animator starts out underwater, see <see cref="AnimationController" />).
    /// </summary>
    private bool isUnderwater = true;

    private bool isWelding;

    private RemotePlayerToolLook? toolLook;

    private GameObject pdaModel;
    private int pdaVisibilityChange;

    private readonly PlayerModelManager playerModelManager;
    private readonly PlayerVitalsManager playerVitalsManager;
    private readonly FMODWhitelist fmodWhitelist;
    private RemotePlayerEquipment? equipment;

    public PlayerContext PlayerContext { get; }
    public GameObject? Body { get; private set; }
    public GameObject PlayerModel { get; private set; }
    public Rigidbody RigidBody { get; private set; }
    public CapsuleCollider Collider { get; private set; }
    public ArmsController ArmsController { get; private set; }
    public AnimationController AnimationController { get; private set; }
    public ItemsContainer Inventory { get; private set; }
    public Transform ItemAttachPoint { get; private set; }
    public RemotePlayerVitals vitals { get; private set; }

    public SessionId SessionId => PlayerContext.SessionId;
    public string PlayerName => PlayerContext.PlayerName;
    public PlayerSettings PlayerSettings => PlayerContext.PlayerSettings;

    public Vehicle Vehicle { get; private set; }
    public SubRoot SubRoot { get; private set; }
    public EscapePod? EscapePod { get; private set; }
    public PilotingChair PilotingChair { get; private set; }
    public InfectedMixin InfectedMixin { get; private set; }
    public LiveMixin LiveMixin { get; private set; }

    public bool InCinematic { get; set; }

    /// <summary>
    ///     The tool in this player's hand, or null.
    /// </summary>
    public PlayerTool? HeldTool { get; private set; }

    public readonly Event<RemotePlayer> PlayerDeathEvent = new();

    public readonly Event<RemotePlayer> PlayerDisconnectEvent = new();

    /// <summary>
    ///     A body made again after the last one was destroyed by something other than this player's leaving (see
    ///     <see cref="EnsureBody" />).
    /// </summary>
    public event System.Action<RemotePlayer>? BodyRebuilt;

    /// <summary>
    ///     Set once this player left: their body is gone for good then.
    /// </summary>
    private bool removed;

    /// <summary>
    ///     Where the body last was in the world, to put a body made again there.
    /// </summary>
    private Vector3 lastWorldPosition;
    private Quaternion lastWorldRotation = Quaternion.identity;

    public CyclopsPawn Pawn { get; set; }

    public RemotePlayer(PlayerContext playerContext, PlayerModelManager playerModelManager, PlayerVitalsManager playerVitalsManager, FMODWhitelist fmodWhitelist)
    {
        PlayerContext = playerContext;
        this.playerModelManager = playerModelManager;
        this.playerVitalsManager = playerVitalsManager;
        this.fmodWhitelist = fmodWhitelist;
    }

    /// <param name="playerBody">A copy of <paramref name="bodyPrototype" />.</param>
    /// <param name="bodyPrototype">What the body was copied from, to tell what was made for this body only.</param>
    public void InitializeGameObject(GameObject playerBody, GameObject bodyPrototype)
    {
        Body = playerBody;
        this.bodyPrototype = bodyPrototype;
        Body.name = PlayerName;

        RigidBody = Body.AddComponent<Rigidbody>();
        RigidBody.useGravity = false;
        RigidBody.interpolation = RigidbodyInterpolation.Interpolate;
        // Fish only fear bodies heavy enough (Scareable.minMass): this body weighs what the player does
        if (Player.main && Player.main.TryGetComponent(out Rigidbody playerRigidbody))
        {
            RigidBody.mass = playerRigidbody.mass;
        }

        NitroxEntity.SetNewId(Body, PlayerContext.PlayerNitroxId);

        // Get player
        PlayerModel = Body.RequireGameObject("player_view");
        // Move variables to keep player animations from mirroring and for identification
        ArmsController = PlayerModel.GetComponent<ArmsController>();
        ArmsController.smoothSpeedUnderWater = 0;
        ArmsController.smoothSpeedAboveWater = 0;

        // ConditionRules has Player.Main based conditions from ArmsController
        PlayerModel.GetComponent<ConditionRules>().enabled = false;

        AnimationController = PlayerModel.AddComponent<AnimationController>();

        Transform inventoryTransform = new GameObject("Inventory").transform;
        inventoryTransform.SetParent(Body.transform);
        Inventory = new ItemsContainer(6, 8, inventoryTransform, $"NitroxInventoryStorage_{PlayerName}", null);

        ItemAttachPoint = PlayerModel.transform.Find(PlayerEquipmentConstants.ITEM_ATTACH_POINT_GAME_OBJECT_NAME);

        CoroutineUtils.StartCoroutineSmart(playerModelManager.AttachPing(this));
        playerModelManager.BeginApplyPlayerColor(this);
        equipment = new RemotePlayerEquipment(Player.main.transform.Find("body"), Body.transform, PlayerName);
        SetupBody();
        SetupSkyAppliers();
        SetupPlayerSounds();
        SetupMixins();
        SetupPda();
        SetupArmAim();
        toolLook = Body.AddComponent<RemotePlayerToolLook>();
        toolLook.Initialize(this);

        PlayerAnimation animation = PlayerContext.Animation;
        UpdateAnimationAndCollider((AnimChangeType)animation.Type, (AnimChangeState)animation.State);

        vitals = playerVitalsManager.CreateOrFindForPlayer(this);
        RefreshVitalsVisibility();

        PlayerDisconnectEvent.AddHandler(Body, _ =>
        {
            Pawn?.Unregister();
            Pawn = null;
        });

        PlayerDeathEvent.AddHandler(Body, _ =>
        {
            ResetStates();
        });

        Body.AddComponent<RemoteBodyWatch>().Init(this);
    }

    /// <summary>
    ///     Whether this player is still to be shown: true once their body is gone for good (they left).
    /// </summary>
    public bool IsRemoved => removed;

    /// <summary>
    ///     Makes the body again if something other than this player's leaving destroyed it. Every packet about this player
    ///     acted on a body that was gone, and threw, until they reconnected (and on reconnecting a second, frozen copy was
    ///     left): their body is rebuilt instead, where it last was, and the next packets place it.
    /// </summary>
    /// <returns>Whether there is a body.</returns>
    private bool EnsureBody()
    {
        if (Body)
        {
            return true;
        }
        if (!RemoteBodyRules.ShouldRebuild(bodyPrototype, removed))
        {
            return false;
        }
        RebuildBody();
        return Body;
    }

    private void RebuildBody()
    {
        Log.Warn($"[RPB1] {PlayerName}'s body was destroyed while they are still in the game; making it again at {lastWorldPosition}");
        try
        {
            Pawn?.Unregister();
        }
        catch (System.Exception ex)
        {
            Log.Warn($"[RPB1] Could not leave the Cyclops of {PlayerName}'s lost body: {ex.Message}");
        }
        Pawn = null;
        cyclopsWalk.Reset();
        Vehicle = null;
        SubRoot = null;
        EscapePod = null;
        PilotingChair = null;
        HeldTool = null;
        InCinematic = false;
        pdaModel = null;
        toolLook = null;
        equipment = null;

        GameObject prototype = bodyPrototype!;
        GameObject body = Object.Instantiate(prototype, null, false);
        body.transform.SetPositionAndRotation(lastWorldPosition, lastWorldRotation);
        body.SetActive(true);
        InitializeGameObject(body, prototype);
        BodyRebuilt?.Invoke(this);
    }

    public void Attach(Transform transform, bool keepWorldTransform = false)
    {
        if (!EnsureBody())
        {
            return;
        }
        Body.transform.SetParent(transform);

        if (!keepWorldTransform)
        {
            UWE.Utils.ZeroTransform(Body);
        }

        SkyEnvironmentChanged.Broadcast(Body, transform);
    }

    public void Detach()
    {
        if (!EnsureBody())
        {
            return;
        }
        Body.transform.SetParent(null);
        SkyEnvironmentChanged.Broadcast(Body, (GameObject)null);
    }

    public void UpdatePosition(Vector3 position, Vector3 velocity, Quaternion bodyRotation, Quaternion aimingRotation)
    {
        // Where a body made again would go (EnsureBody), also before the first one is made
        lastWorldPosition = position;
        lastWorldRotation = bodyRotation;

        // It might happen that we get movement packets before the body is actually initialized which is not too bad
        if (!EnsureBody())
        {
            return;
        }

        Body.SetActive(true);

        if (InCinematic)
        {
            // The cinematic (ladder, hatch, bed) places the body itself. A velocity from movement packets sent in the
            // meantime would push it out of the animation.
            RigidBody.velocity = Vector3.zero;
            RigidBody.angularVelocity = Vector3.zero;
            return;
        }

        // When receiving movement packets, a player can not be controlling a vehicle (they can walk through subroots though).
        SetVehicle(null);
        SetPilotingChair(null);
        StopCyclopsWalk();

        // Position and rotations come in the world's, inside a base too (PlayerMovementBroadcaster).
        Vector3 worldPosition = position;

        float teleportThreshold = MovementHelper.GetTeleportThreshold(velocity.magnitude);
        MovementHelper.TeleportIfTooFar(Body.transform, RigidBody, worldPosition, bodyRotation, teleportThreshold);

        AnimationController.AimingRotation = aimingRotation;
        AnimationController.UpdatePlayerAnimations = true;
        AnimationController.Velocity = MovementHelper.GetCorrectedVelocity(worldPosition, velocity, Body.transform.position, Time.fixedDeltaTime);

        // A player who stopped sends no further packet (PlayerMovementThrottle), so the corrective speed computed
        // above would never be taken back and the body would drift or spin: it is put in place instead
        if (PlayerMovementThrottle.IsStop(velocity.magnitude))
        {
            AnimationController.Velocity = Vector3.zero;
            Body.transform.SetPositionAndRotation(worldPosition, bodyRotation);
            RigidBody.velocity = Vector3.zero;
            RigidBody.angularVelocity = Vector3.zero;
            return;
        }

        RigidBody.velocity = AnimationController.Velocity;
        RigidBody.angularVelocity = MovementHelper.GetCorrectedAngularVelocity(bodyRotation, Vector3.zero, Body.transform.rotation, Time.fixedDeltaTime);
    }

    public void UpdatePositionInCyclops(Vector3 localPosition, Quaternion localRotation, Quaternion localAimingRotation)
    {
        if (!EnsureBody() || Pawn == null || PilotingChair)
        {
            return;
        }

        // Same rule as in UpdatePosition: while a cinematic plays (e.g. climbing the Cyclops ladder), movement packets
        // must not switch the normal animations back on.
        if (!InCinematic)
        {
            SetVehicle(null);

            // The pitch only matters to the animation (view_pitch), and is relative to the Cyclops like the body
            AnimationController.AimingRotation = localAimingRotation;
            AnimationController.UpdatePlayerAnimations = true;
        }

        // The walk is measured in the Cyclops' frame from this game's clock, and turned into the world frame the
        // animation expects, with the Cyclops' heading at the moment it is shown
        cyclopsWalk.OnPacket(localPosition, Time.time);
        AnimationController.VelocityProvider = CyclopsWalkWorldVelocity;

        Pawn.Handle.transform.localPosition = localPosition;
        Pawn.Handle.transform.localRotation = localRotation;
    }

    private Vector3 CyclopsWalkWorldVelocity()
    {
        Vector3 localVelocity = cyclopsWalk.GetVelocity(Time.time);
        return SubRoot ? SubRoot.transform.rotation * localVelocity : localVelocity;
    }

    private void StopCyclopsWalk()
    {
        cyclopsWalk.Reset();
        if (AnimationController)
        {
            AnimationController.VelocityProvider = null;
        }
    }

    public void SetPilotingChair(PilotingChair newPilotingChair)
    {
        if (!EnsureBody())
        {
            return;
        }
        if (PilotingChair != newPilotingChair)
        {
            PilotingChair = newPilotingChair;

            CyclopsMovementReplicator cyclopsMovementReplicator = null;

            // For unexpected and expected cases, for example when a player is driving a cyclops but the cyclops is destroyed
            if (!SubRoot)
            {
                Log.Error("Player changed PilotingChair but is not in SubRoot!");
            }
            else
            {
                cyclopsMovementReplicator = SubRoot.gameObject.EnsureComponent<CyclopsMovementReplicator>();
            }

            if (PilotingChair)
            {
                Attach(PilotingChair.sittingPosition.transform);
                ArmsController.SetWorldIKTarget(PilotingChair.leftHandPlug, PilotingChair.rightHandPlug);

                if (cyclopsMovementReplicator)
                {
                    cyclopsMovementReplicator.Enter(this);
                }

                if (SubRoot)
                {
                    SkyEnvironmentChanged.Broadcast(Body, SubRoot);
                }

                AnimationController.UpdatePlayerAnimations = false;
            }
            else
            {
                SetSubRoot(SubRoot, true);
                ArmsController.SetWorldIKTarget(null, null);

                if (cyclopsMovementReplicator)
                {
                    cyclopsMovementReplicator.Exit();
                }
            }

            bool isKinematic = newPilotingChair;
            UWE.Utils.SetIsKinematicAndUpdateInterpolation(RigidBody, isKinematic, true);
            AnimationController["cyclops_steering"] = newPilotingChair;
        }
    }

    public void SetSubRoot(SubRoot newSubRoot, bool force = false)
    {
        if (!EnsureBody())
        {
            return;
        }
        if (SubRoot != newSubRoot || force)
        {
            // Unregister from previous cyclops
            Pawn?.Unregister();
            Pawn = null;
            StopCyclopsWalk();

            if (newSubRoot)
            {
                Attach(newSubRoot.transform, true);

                // Register in new cyclops
                if (newSubRoot.TryGetComponent(out NitroxCyclops nitroxCyclops))
                {
                    nitroxCyclops.OnPlayerEnter(this);
                }
            }
            else
            {
                Detach();
            }

            SubRoot = newSubRoot;
        }
    }

    public void SetEscapePod(EscapePod? newEscapePod)
    {
        if (!EnsureBody())
        {
            return;
        }
        if (EscapePod != newEscapePod)
        {
            if (newEscapePod)
            {
                Attach(newEscapePod.transform, true);
            }
            else
            {
                Detach();
            }

            EscapePod = newEscapePod;
        }
    }

    public void SetVehicle(Vehicle newVehicle)
    {
        if (!EnsureBody())
        {
            return;
        }
        if (Vehicle != newVehicle)
        {
            if (Vehicle)
            {
                Vehicle.mainAnimator.SetBool(animatorPlayerIn, false);

                Detach();
                ArmsController.SetWorldIKTarget(null, null);

                if (Vehicle.TryGetComponent(out VehicleMovementReplicator vehicleMovementReplicator))
                {
                    vehicleMovementReplicator.Exit();
                }
            }

            if (newVehicle)
            {
                newVehicle.mainAnimator.SetBool(animatorPlayerIn, true);

                Attach(newVehicle.playerPosition.transform);
                ArmsController.SetWorldIKTarget(newVehicle.leftHandPlug, newVehicle.rightHandPlug);

                // From here, a basic issue can happen.
                // When a vehicle is docked since we joined a game and another player undocks him before the local player does,
                // no VehicleMovementReplicator can be found on the vehicle because they are only created when receiving SimulationOwnership packets
                // Therefore we need to make sure that the VehicleMovementReplicator component exists before using it
                switch (newVehicle)
                {
                    case SeaMoth:
                        newVehicle.gameObject.EnsureComponent<SeamothMovementReplicator>().Enter(this);
                        break;
                    case Exosuit:
                        newVehicle.gameObject.EnsureComponent<ExosuitMovementReplicator>().Enter(this);
                        break;
                }

                AnimationController.UpdatePlayerAnimations = false;
            }

            bool isKinematic = newVehicle;
            UWE.Utils.SetIsKinematicAndUpdateInterpolation(RigidBody, isKinematic, true);

            Vehicle = newVehicle;

            AnimationController["in_seamoth"] = newVehicle is SeaMoth;
            AnimationController["in_exosuit"] = AnimationController["using_mechsuit"] = newVehicle is Exosuit;

            // In case we are dismissing the current seamoth to enter the cyclops through a docking,
            // we need to setup the player back in the cyclops
            if (!newVehicle && SubRoot)
            {
                SetSubRoot(SubRoot, true);
            }
        }
    }

    /// <summary>
    /// Drops the remote player, swimming where he is. Resets its animator.
    /// </summary>
    public void ResetStates()
    {
        if (!EnsureBody())
        {
            return;
        }
        SetPilotingChair(null);
        SetVehicle(null);
        SetSubRoot(null);
        InCinematic = false;
        AnimationController.UpdatePlayerAnimations = true;
        AnimationController.Reset();
        ArmsController.SetWorldIKTarget(null, null);
        if (pdaModel)
        {
            pdaVisibilityChange++;
            pdaModel.SetActive(false);
        }
        equipment?.ShowAllSlots();
        RestoreLastingPose();
    }

    /// <summary>
    ///     The rebind in <see cref="ResetStates" /> puts every animator parameter back to its default, but some of what they
    ///     showed is still true: the player is still underwater or not, and may still hold their tool (a Cyclops or vehicle
    ///     that was destroyed around them does not take it).
    /// </summary>
    private void RestoreLastingPose()
    {
        AnimationController["is_underwater"] = isUnderwater;
        UpdateCollider();

        if (HeldTool && ItemAttachPoint && HeldTool.transform.IsChildOf(ItemAttachPoint))
        {
            AnimationController.SetBoolIfPresent($"holding_{HeldTool.animToolName}", true);
            AnimationController.SetBoolIfPresent("holding_tool", true);
            RequestArmsReconfigure();
        }
        else
        {
            HeldTool = null;
        }
    }

    public void Destroy()
    {
        Log.Info($"{PlayerName} left the game");
        Log.InGame(Language.main.Get("Nitrox_PlayerLeft").Replace("{PLAYER}", PlayerName));
        removed = true;
        if (!Body)
        {
            // Destroyed by something else before (see EnsureBody): nothing of it is left to clean
            return;
        }
        ResetStates();
        NitroxEntity.RemoveFrom(Body);
        BodyRenderResources.Release(Body, bodyPrototype);
        Object.DestroyImmediate(Body);
    }

    public void UpdateAnimationAndCollider(AnimChangeType type, AnimChangeState state)
    {
        if (!EnsureBody())
        {
            return;
        }
        switch (type)
        {
            case AnimChangeType.UNDERWATER:
                isUnderwater = state != AnimChangeState.OFF;
                AnimationController["is_underwater"] = isUnderwater;
                break;
            case AnimChangeType.INFECTION_REVEAL:
                // Player.TriggerInfectionRevealAsync sets a trigger, and takes the gloves off for the look at the hand
                if (state == AnimChangeState.ON)
                {
                    AnimationController.SetTrigger("player_infected");
                    equipment?.HideSlotFor(GLOVES_SLOT, INFECTION_REVEAL_GLOVES_HIDDEN_SECONDS);
                }
                break;
            case AnimChangeType.USING_PDA:
                AnimationController.SetSwitch(PlayerAnimationParameters.Switches[type], state == AnimChangeState.ON);
                SetPdaVisible(state == AnimChangeState.ON);
                break;
            default:
                if (PlayerAnimationParameters.Switches.TryGetValue(type, out string switchName))
                {
                    AnimationController.SetSwitch(switchName, state == AnimChangeState.ON);
                }
                else if (PlayerAnimationParameters.Triggers.TryGetValue(type, out string triggerName))
                {
                    // The animator is put back by ResetStates when this player respawns.
                    AnimationController.SetTrigger(triggerName);
                }
                break;
        }

        // The Dive Reel animates along with the arm (DiveReel.UpdateEquipped, DiveReel.SetDiveReelOutOfAmmoAnimator)
        if (HeldTool is DiveReel diveReel && diveReel.animationController)
        {
            if (type == AnimChangeType.DIVE_REEL_RESET)
            {
                diveReel.animationController.SetTrigger("divereel_reset");
            }
            else if (type == AnimChangeType.DIVE_REEL_OUT_OF_AMMO)
            {
                diveReel.animationController.SetBool("divereel_outofammo", state == AnimChangeState.ON);
            }
        }

        UpdateCollider();
    }

    private void UpdateCollider()
    {
        if (!Collider)
        {
            return;
        }
        // Rough estimation for different collider boxes in different animation stages
        if (AnimationController["is_underwater"])
        {
            Collider.center = new Vector3(0f, -0.3f, 0f);
            Collider.height = 0.5f;
        }
        else
        {
            Collider.center = new Vector3(0f, -0.8f, 0f);
            Collider.height = 1.5f;
        }
    }

    /// <summary>
    ///     The body is a copy of the local player's and so includes the PDA they hold, switched off. Its script only acts
    ///     when the local player's own code calls it, which never happens for a copy, so it can be shown as a plain model.
    /// </summary>
    private void SetupPda()
    {
        PDA pda = Body.GetComponentInChildren<PDA>(true);
        if (!pda)
        {
            Log.Warn($"[{nameof(RemotePlayer)}] No PDA model found on the body of {PlayerName}; their PDA will not be shown");
            return;
        }
        pdaModel = pda.gameObject;
        pdaModel.SetActive(false);
    }

    /// <summary>
    ///     The PDA model in this body's hand. <c>ArmsController.Start</c> gives the arms the local player's PDA, whose
    ///     being open would then decide this body's IK (see <c>ArmsController_Start_Patch</c>).
    /// </summary>
    public PDA? Pda => pdaModel ? pdaModel.GetComponent<PDA>() : null;

    private void SetPdaVisible(bool visible)
    {
        if (!pdaModel)
        {
            return;
        }

        pdaVisibilityChange++;
        if (visible)
        {
            pdaModel.SetActive(true);
            RequestArmsReconfigure();
            return;
        }
        // The game also keeps the PDA in the hand until the arm has gone down (PDA.Close and PDA.Deactivated).
        CoroutineHost.StartCoroutine(HidePdaAfterLowering(pdaVisibilityChange));
    }

    private IEnumerator HidePdaAfterLowering(int change)
    {
        yield return new WaitForSeconds(PDA_LOWERING_SECONDS);
        if (change == pdaVisibilityChange && pdaModel)
        {
            pdaModel.SetActive(false);
            RequestArmsReconfigure();
        }
    }

    public bool IsUnderwater => isUnderwater;

    /// <summary>
    ///     Where the player looks, in the world.
    /// </summary>
    public Vector3 AimDirection
    {
        get
        {
            Vector3 aim = AnimationController ? AnimationController.AimingRotation * Vector3.forward : Body.transform.forward;
            // Inside a Cyclops the aim is sent relative to it
            return Pawn != null && SubRoot ? SubRoot.transform.rotation * aim : aim;
        }
    }

    /// <param name="grabbedId">What this player's propulsion cannon holds, or null.</param>
    public void SetPropulsionGrab(NitroxId? grabbedId)
    {
        if (toolLook)
        {
            toolLook.SetPropulsionGrab(grabbedId);
        }
    }

    public void SetWelding(bool welding)
    {
        isWelding = welding;
        ShowWelding();
    }

    /// <summary>
    ///     The sparks and sound of the welder in this player's hand, as <c>Welder.Update</c> shows them for the local player.
    /// </summary>
    private void ShowWelding()
    {
        if (!ItemAttachPoint)
        {
            return;
        }
        Welder welder = ItemAttachPoint.GetComponentInChildren<Welder>(true);
        if (!welder)
        {
            return;
        }
        if (welder.weldSound)
        {
            if (isWelding)
            {
                welder.weldSound.Play();
            }
            else
            {
                welder.weldSound.Stop();
            }
        }
        if (welder.fxControl)
        {
            if (isWelding && MiscSettings.flashes)
            {
                welder.fxControl.Play(isUnderwater ? 1 : 0);
            }
            else
            {
                welder.fxControl.StopAndDestroy(0f);
            }
        }
    }

    public void SetHeldTool(PlayerTool? tool)
    {
        if (HeldTool is Welder && HeldTool != tool && isWelding)
        {
            // A welder put away stops welding (Welder_OnHolster_Patch tells it too, but may come later)
            SetWelding(false);
        }
        HeldTool = tool;
        if (tool is Welder && isWelding)
        {
            ShowWelding();
        }
        // ArmsController.Update sets this for the local player every frame; it does not run for this body
        AnimationController.SetBoolIfPresent("holding_tool", tool);
        RequestArmsReconfigure();
        CoroutineHost.StartCoroutine(LogArmsOnceSettled(tool ? tool.name : null));
    }

    /// <summary>
    ///     Diagnostic [RPA1] (<see cref="RemoteArmsDiagnostic" />), once the draw or put-away animation has had time to set
    ///     the pose.
    /// </summary>
    private IEnumerator LogArmsOnceSettled(string? toolName)
    {
        yield return new WaitForSeconds(ARMS_LOG_DELAY_SECONDS);
        if (!Body || !ArmsController)
        {
            yield break;
        }
        string change = toolName != null ? $"drew {toolName}" : "put away their tool";
        Log.Info($"[RPA1] {PlayerName} {change}, body at {Body.transform.position}: {RemoteArmsDiagnostic.Describe(ArmsController)}");
    }

    /// <summary>
    ///     Has the arms' IK (hands on a two-handed tool, on vehicle controls, on the PDA) worked out again on the next
    ///     frame, with this player's own tool and PDA (see <c>ArmsController_Update_Patch</c>).
    /// </summary>
    public void RequestArmsReconfigure()
    {
        if (ArmsController)
        {
            ArmsController.reconfigureWorldTarget = true;
        }
    }

    /// <summary>
    ///     The tool-use event of this body's animation, which the game would otherwise send to the local player's tool.
    ///     Only the look of the tool follows: what the use does is sent by the player's own game.
    /// </summary>
    public void OnToolUseAnimation()
    {
        // DiveReel.OnToolUseAnim plays this on the reel when it throws a node
        if (HeldTool is DiveReel diveReel && diveReel.animationController)
        {
            diveReel.animationController.SetTrigger("divereel_fire");
        }
    }

    /// <param name="equippedItems">The item type in each equipment slot that holds one.</param>
    public void UpdateEquipmentVisibility(IEnumerable<KeyValuePair<string, TechType>> equippedItems)
    {
        equipment?.SetEquipped(equippedItems);
    }

    /// <summary>
    /// Makes the RemotePlayer recognizable as an obstacle for buildings, and as a target for creatures
    /// </summary>
    private void SetupBody()
    {
        // set as a target for reapers
        EcoTarget sharkEcoTarget = Body.AddComponent<EcoTarget>();
        sharkEcoTarget.SetTargetType(EcoTargetType.Shark);

        EcoTarget playerEcoTarget = Body.AddComponent<EcoTarget>();
        playerEcoTarget.SetTargetType(PLAYER_ECO_TARGET_TYPE);

        TechTag techTag = Body.AddComponent<TechTag>();
        techTag.type = TechType.Player;

        RemotePlayerIdentifier identifier = Body.AddComponent<RemotePlayerIdentifier>();
        identifier.RemotePlayer = this;

        if (Player.mainCollider is CapsuleCollider refCollider)
        {
            // This layer lets us have a collider as a trigger without preventing its detection as an obstacle
            Body.layer = LayerID.Useable;
            Collider = Body.AddComponent<CapsuleCollider>();

            Collider.center = Vector3.zero;
            Collider.height = refCollider.height;
            Collider.radius = refCollider.radius;
            Collider.direction = refCollider.direction;
            Collider.contactOffset = refCollider.contactOffset;
            Collider.isTrigger = true;
        }
        else
        {
            Log.Warn("The main collider of the main Player couldn't be found or is not a CapsuleCollider. Collisions for the RemotePlayer won't be created");
        }
    }

    /// <summary>
    ///     The arms aim a held tool (the knife, the scanner, ...) with an AimIK each, at the look target in front of the
    ///     camera: <c>Player/camPivot/camRoot/camOffset/LookTarget</c>. That is outside the body this one was copied from,
    ///     so the copy kept aiming at the local player's look target: a knife in another player's hand was raised above
    ///     their head, towards wherever the local player looked. This body gets a look target of its own, which follows
    ///     this player's view (<see cref="AnimationController.SetLookTarget" />).
    /// </summary>
    private void SetupArmAim()
    {
        Transform lookTarget = new GameObject("RemoteLookTarget").transform;
        lookTarget.SetParent(Body.transform, false);
        foreach (AimIK aim in PlayerModel.GetComponentsInChildren<AimIK>(true))
        {
            aim.solver.target = lookTarget;
        }
        ArmsController.lookTargetTransform = lookTarget;

        // Where the local player's look target rests in front of their camera (ArmsController.Start)
        Vector3 offset = Player.main && Player.main.armsController ? Player.main.armsController.lookTargetResetPos : Vector3.zero;
        if (offset == Vector3.zero)
        {
            offset = DEFAULT_LOOK_TARGET_OFFSET;
        }
        AnimationController.SetLookTarget(lookTarget, offset);
    }

    /// <summary>
    /// Allows the remote player model to have its lighting dynamically adjusted
    /// </summary>
    private void SetupSkyAppliers()
    {
        // SkyAppliers apply the light effects of a lighting source on a set of renderers
        SkyApplier skyApplier = Body.AddComponent<SkyApplier>();
        skyApplier.anchorSky = Skies.Auto;
        skyApplier.emissiveFromPower = false;
        skyApplier.dynamic = true;
        skyApplier.renderers = Body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
    }

    /// <summary>
    /// Sets up all bubbles, breathing and diving sounds to be multiplayer ready
    /// </summary>
    private void SetupPlayerSounds()
    {
        GameObject remotePlayerSoundsRoot = new("RemotePlayerSounds");
        remotePlayerSoundsRoot.transform.SetParent(Body.transform);
        FMODEmitterController emitterController = Body.AddComponent<FMODEmitterController>();
        Body.AddComponent<RemotePlayerSounds>().Init(this, fmodWhitelist);

        static void CopyEmitter(FMOD_CustomEmitter src, FMOD_CustomEmitter dst)
        {
            dst.asset = src.asset;
            // Only a target for what the other player's game sends (FMODEmitterController): it must not start by itself
            dst.playOnAwake = false;
            dst.stopImmediatelyOnDisable = src.stopImmediatelyOnDisable;
            dst.followParent = src.followParent;
            dst.restartOnPlay = src.restartOnPlay;
        }

        // Bubbles
        PlayerBreathBubbles localPlayerBubbles = Player.main.GetComponentInChildren<PlayerBreathBubbles>(true);
        FMOD_CustomEmitter bubblesCustomEmitter = remotePlayerSoundsRoot.AddComponent<FMOD_CustomEmitter>();
        CopyEmitter(localPlayerBubbles.bubbleSound, bubblesCustomEmitter);

        if (fmodWhitelist.IsWhitelisted(bubblesCustomEmitter.asset.path, out float bubblesSoundRadius))
        {
            emitterController.AddEmitter(bubblesCustomEmitter.asset.path, bubblesCustomEmitter, bubblesSoundRadius);
        }
        else
        {
            Log.Error($"[{nameof(RemotePlayer)}] Manual created FMOD emitter for {nameof(PlayerBreathBubbles)} but linked sound is not whitelisted: ({bubblesCustomEmitter.asset.path})");
        }

        // Breathing
        BreathingSound breathingSound = Player.main.GetComponentInChildren<BreathingSound>(true);
        FMOD_CustomEmitter breathingSoundCustomEmitter = remotePlayerSoundsRoot.AddComponent<FMOD_CustomEmitter>();
        breathingSoundCustomEmitter.asset = breathingSound.loopingBreathingSound.asset;

        if (fmodWhitelist.IsWhitelisted(breathingSoundCustomEmitter.asset.path, out float breathingSoundRadius))
        {
            emitterController.AddEmitter(breathingSoundCustomEmitter.asset.path, breathingSoundCustomEmitter, breathingSoundRadius);
        }
        else
        {
            Log.Error($"[{nameof(RemotePlayer)}] Manual created FMOD emitter for {nameof(BreathingSound)} but linked sound is not whitelisted: ({breathingSoundCustomEmitter.asset.path})");
        }
    }

    /// <summary>
    /// An InfectedMixin is required for behaviours like <see cref="AggressiveWhenSeeTarget"/> which look for this on the target they find
    /// </summary>
    private void SetupMixins()
    {
        InfectedMixin = Body.AddComponent<InfectedMixin>();
        InfectedMixin.shaderKeyWord = InfectedMixin.uwe_playerinfection;
        Renderer renderer = PlayerModel.transform.Find("male_geo/diveSuit/diveSuit_hands_geo").GetComponent<Renderer>();
        InfectedMixin.renderers = [renderer];

        LiveMixin = Body.AddComponent<LiveMixin>();
        LiveMixin.data = new()
        {
            maxHealth = 100,
            broadcastKillOnDeath = false
        };
        LiveMixin.health = 100;
        // We set the remote player to invincible because we only want this component to be detectable but not to work
        LiveMixin.invincible = true;
    }

    public void UpdateHealthAndInfection(float health, float infection)
    {
        if (LiveMixin)
        {
            LiveMixin.health = health;
        }

        if (InfectedMixin)
        {
            InfectedMixin.infectedAmount = infection;
            InfectedMixin.UpdateInfectionShading();
        }
    }

    public void SetGameMode(SubnauticaGameMode gameMode)
    {
        PlayerContext.GameMode = gameMode;
        RefreshVitalsVisibility();
    }

    private void RefreshVitalsVisibility()
    {
        if (vitals)
        {
            vitals.SetGameMode(PlayerContext.GameMode);
        }
    }

    /// <summary>
    /// Adaptation of <see cref="Player.CanBeAttacked"/> for remote players.
    /// NB: This doesn't check for other player's use of 'invisible' command
    /// </summary>
    public bool CanBeAttacked()
    {
        return !SubRoot && !EscapePod && PlayerContext.GameMode != SubnauticaGameMode.CREATIVE;
    }
}

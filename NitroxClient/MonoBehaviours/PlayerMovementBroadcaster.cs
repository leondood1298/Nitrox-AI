using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Cyclops;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

public class PlayerMovementBroadcaster : MonoBehaviour
{
    private LocalPlayer localPlayer;
    private readonly PlayerMovementThrottle movementThrottle = new();
    private readonly PlayerMovementThrottle inCyclopsThrottle = new();

    public void Awake()
    {
        localPlayer = this.Resolve<LocalPlayer>();
    }

    public void Update()
    {
        // TODO: Replace this temporary fix. Mostly prevents server console being spammed with warnings when a client is in the queue.
        // There should be a way to block all packets from being sent when in the join queue or during initial sync.
        if (!IsInSession(Multiplayer.Main.InitialSyncCompleted, localPlayer.SessionId.HasValue))
        {
            return;
        }

        // As in single player, the server keeps the position in the cockpit after the launch
        if (LaunchRocket.launchStarted)
        {
            return;
        }

        // Freecam does disable main camera control
        // But it's also disabled when driving the cyclops through a cyclops camera (content.activeSelf is only true when controlling through a cyclops camera)
        // and when controlling a scanner room camera. Without further packets, the body would drift on with its last velocity for the other players
        bool isControllingMapRoomCamera = uGUI_CameraDrone.main.GetCamera();
        if (!MainCameraControl.main.isActiveAndEnabled &&
            !uGUI_CameraCyclops.main.content.activeSelf && !isControllingMapRoomCamera)
        {
            return;
        }

        if (BroadcastPlayerInCyclopsMovement())
        {
            return;
        }

        // The game counts controlling a scanner room camera as piloting, but the player remains in front of the screen
        if (Player.main.isPiloting && !isControllingMapRoomCamera)
        {
            return;
        }

        Vector3 currentPosition = Player.main.transform.position;
        Vector3 playerVelocity = Player.main.playerController.velocity;

        // IDEA: possibly only CameraRotation is of interest, because bodyrotation is extracted from that.
        Quaternion bodyRotation = MainCameraControl.main.viewModel.transform.rotation;
        // Aiming only turns the scanner room camera while controlling one
        Quaternion aimingRotation = isControllingMapRoomCamera ? bodyRotation : Player.main.camRoot.GetAimingTransform().rotation;

        // World rotations, inside a base too: the server gives the body rotation back on joining as a world rotation
        if (!movementThrottle.ShouldSend(currentPosition.ToDto(), bodyRotation.ToDto(), aimingRotation.ToDto(), playerVelocity.magnitude, Time.unscaledTime))
        {
            return;
        }
        localPlayer.BroadcastLocation(currentPosition, playerVelocity, bodyRotation, aimingRotation);
    }

    // A kicked client stays in the world behind its message with no session
    internal static bool IsInSession(bool initialSyncCompleted, bool hasSessionId) => initialSyncCompleted && hasSessionId;

    private bool BroadcastPlayerInCyclopsMovement()
    {
        if (!Player.main.isPiloting && Player.main.TryGetComponent(out CyclopsMotor cyclopsMotor) && cyclopsMotor.Pawn != null)
        {
            Transform pawnTransform = cyclopsMotor.Pawn.Handle.transform;
            movementThrottle.Reset();
            NitroxQuaternion localAimingRotation = (Player.main.transform.parent.rotation.GetInverse() * Player.main.camRoot.GetAimingTransform().rotation).ToDto();
            // The packet has no speed: a still player is one that stopped moving, turning and looking around
            if (inCyclopsThrottle.ShouldSend(pawnTransform.localPosition.ToDto(), pawnTransform.localRotation.ToDto(), localAimingRotation, 0f, Time.unscaledTime))
            {
                PlayerInCyclopsMovement packet = new(localPlayer.SessionId.Value, pawnTransform.localPosition.ToDto(), pawnTransform.localRotation.ToDto(), localAimingRotation);
                this.Resolve<IPacketSender>().Send(packet);
            }
            return true;
        }
        inCyclopsThrottle.Reset();
        return false;
    }
}

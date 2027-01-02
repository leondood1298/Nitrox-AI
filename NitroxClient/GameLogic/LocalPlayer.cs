using System;
using Nitrox.Model.Core;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.GameLogic.PlayerAnimation;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NitroxClient.GameLogic;

public class LocalPlayer : ILocalNitroxPlayer
{
    private readonly IMultiplayerSession multiplayerSession;
    private readonly IPacketSender packetSender;
    private readonly ThrottledPacketSender throttledPacketSender;
    private readonly Lazy<GameObject> body;
    private readonly Lazy<GameObject> playerModel;
    private readonly Lazy<GameObject> bodyPrototype;

    public GameObject Body => body.Value;

    public GameObject PlayerModel => playerModel.Value;

    public GameObject BodyPrototype => bodyPrototype.Value;

    public string PlayerName => multiplayerSession.AuthenticationContext.Username;
    /// <summary>
    ///     Gets the player id. The session is lost on disconnect, then this is <see cref="SessionId.SERVER_ID" />.
    /// </summary>
    public SessionId SessionId => multiplayerSession.Reservation?.SessionId ?? SessionId.SERVER_ID;
    public PlayerSettings PlayerSettings => multiplayerSession.PlayerSettings;
    public Perms Permissions { get; set; }
    public IntroCinematicMode IntroCinematicMode { get; set; }
    public bool KeepInventoryOnDeath { get; set; }
    public bool MarkDeathPointsWithBeacon { get; set; }

    public LocalPlayer(IMultiplayerSession multiplayerSession, IPacketSender packetSender, ThrottledPacketSender throttledPacketSender)
    {
        this.multiplayerSession = multiplayerSession;
        this.packetSender = packetSender;
        this.throttledPacketSender = throttledPacketSender;
        body = new Lazy<GameObject>(() => Player.main.RequireGameObject("body"));
        playerModel = new Lazy<GameObject>(() => Body.RequireGameObject("player_view"));
        bodyPrototype = new Lazy<GameObject>(CreateBodyPrototype);
        Permissions = Perms.PLAYER;
        IntroCinematicMode = IntroCinematicMode.NONE;
        KeepInventoryOnDeath = false;
        MarkDeathPointsWithBeacon = false;
    }

    public void BroadcastLocation(Vector3 location, Vector3 velocity, Quaternion bodyRotation, Quaternion aimingRotation)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }

        PlayerMovement playerMovement = new(SessionId, location.ToDto(), velocity.ToDto(), bodyRotation.ToDto(), aimingRotation.ToDto());

        packetSender.Send(playerMovement);
    }

    public void AnimationChange(AnimChangeType type, AnimChangeState state)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new AnimationChangeEvent(SessionId, new(type, state)));
    }

    public void BroadcastWelderUse(bool welding)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new WelderUse(SessionId, welding));
    }

    public void InPrecursorChange(bool inPrecursor)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new UpdateInPrecursor(inPrecursor));
    }

    public void DisplaySurfaceWaterChange(bool displaySurfaceWater)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new UpdateDisplaySurfaceWater(displaySurfaceWater));
    }

    public void BroadcastStats(float oxygen, float maxOxygen, float health, float food, float water, float infectionAmount)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new PlayerStats(SessionId, oxygen, maxOxygen, health, food, water, infectionAmount));
    }

    public void BroadcastDeath(Vector3 deathPosition)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new PlayerDeathEvent(SessionId, deathPosition.ToDto()));
    }

    public void DeathMarkerReached(NitroxVector3 position)
    {
        packetSender.Send(new DeathMarkerReached(position));
    }

    public void BroadcastSubrootChange(Optional<NitroxId> subrootId)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new SubRootChanged(SessionId, subrootId));
    }

    public void BroadcastEscapePodChange(Optional<NitroxId> escapePodId)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new EscapePodChanged(SessionId, escapePodId));
    }

    public void BroadcastWeld(NitroxId id, float healthAdded) => packetSender.Send(new WeldAction(id, healthAdded));

    public void BroadcastHeldItemChanged(NitroxId itemId, PlayerHeldItemChanged.ChangeType techType, NitroxTechType? isFirstTime)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new PlayerHeldItemChanged(SessionId, itemId, techType, isFirstTime));
    }

    public void BroadcastQuickSlotsBindingChanged(Optional<NitroxId>[] slotItemIds) => throttledPacketSender.SendThrottled(new PlayerQuickSlotsBindingChanged(slotItemIds), (packet) => 1);

    public void BroadcastBenchChanged(NitroxId bench, BenchChanged.BenchChangeState changeState)
    {
        if (SessionId == SessionId.SERVER_ID)
        {
            return;
        }
        packetSender.Send(new BenchChanged(SessionId, bench, changeState));
    }

    private GameObject CreateBodyPrototype()
    {
        GameObject prototype = Body;

        // Cheap fix for showing head, much easier since male_geo contains many different heads
        prototype.GetComponentInParent<Player>().head.shadowCastingMode = ShadowCastingMode.On;
        GameObject clone = Object.Instantiate(prototype, Multiplayer.Main.transform, false);
        prototype.GetComponentInParent<Player>().head.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        clone.SetActive(false);
        clone.name = "RemotePlayerPrototype";

        // Removing items that are held in hand
        foreach (Transform child in clone.transform.Find($"player_view/{PlayerEquipmentConstants.ITEM_ATTACH_POINT_GAME_OBJECT_NAME}"))
        {
            if (!child.gameObject.name.Contains("attach1_"))
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        // BreathingSound and PlayerBreathBubbles follow the local player whichever body they are on;
        // a remote body gets its own (RemotePlayer.SetupPlayerSounds)
        int removed = 0;
        foreach (BreathingSound breathing in clone.GetComponentsInChildren<BreathingSound>(true))
        {
            Object.DestroyImmediate(breathing);
            removed++;
        }
        foreach (PlayerBreathBubbles bubbles in clone.GetComponentsInChildren<PlayerBreathBubbles>(true))
        {
            Object.DestroyImmediate(bubbles);
            removed++;
        }
        Log.Info($"[{nameof(LocalPlayer)}] Removed {removed} breathing component(s) bound to the local player from the body prototype");

        return clone;
    }
}

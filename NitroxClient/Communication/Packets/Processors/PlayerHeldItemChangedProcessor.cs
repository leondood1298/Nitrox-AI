using System;
using System.Collections;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PlayerHeldItemChangedProcessor : IClientPacketProcessor<PlayerHeldItemChanged>
{
    /// <summary>
    ///     The item entity may have just been spawned by another client and not exist here yet: it is waited for this many
    ///     frames before concluding that it does not exist.
    /// </summary>
    private const int MAX_WAIT_FRAMES = 10;

    private readonly PlayerManager playerManager;
    private readonly RemoteHeldItems remoteHeldItems;
    private readonly FireExtinguishers fireExtinguishers;
    private int defaultLayer;
    private int viewModelLayer;

    public PlayerHeldItemChangedProcessor(PlayerManager playerManager, RemoteHeldItems remoteHeldItems, FireExtinguishers fireExtinguishers)
    {
        this.playerManager = playerManager;
        this.remoteHeldItems = remoteHeldItems;
        this.fireExtinguishers = fireExtinguishers;

        if (NitroxEnvironment.IsNormal)
        {
            SetupLayers();
        }
    }

    public Task Process(ClientProcessorContext context, PlayerHeldItemChanged packet)
    {
        long update = remoteHeldItems.Received(packet.SessionId);
        // Runs up to its first yield right away, so an item that exists is shown in this frame
        CoroutineHost.StartCoroutine(ProcessWhenReady(packet, update));
        return Task.CompletedTask;
    }

    private IEnumerator ProcessWhenReady(PlayerHeldItemChanged packet, long update)
    {
        for (int frame = 0; frame <= MAX_WAIT_FRAMES; frame++)
        {
            if (!remoteHeldItems.IsNewest(packet.SessionId, update))
            {
                // A newer update of this player was received (or they left): applying this one would undo it
                yield break;
            }

            if (NitroxEntity.TryGetObjectFrom(packet.ItemId, out GameObject item) && item.TryGetComponent(out Pickupable pickupable) &&
                // An item just spawned may not be in the remote inventory yet; one held without an inventory (the Mobile
                // Vehicle Bay) never will be, so after the wait it is shown all the same
                (pickupable.inventoryItem != null || frame == MAX_WAIT_FRAMES))
            {
                Process(packet, item, pickupable);
                yield break;
            }

            if (frame < MAX_WAIT_FRAMES)
            {
                yield return null;
            }
        }

        Log.Warn($"[{nameof(PlayerHeldItemChangedProcessor)}] Could not find entity with id: {packet.ItemId}.");
    }

    private void Process(PlayerHeldItemChanged packet, GameObject item, Pickupable pickupable)
    {
        if (!playerManager.TryFind(packet.SessionId, out RemotePlayer player))
        {
            Log.Warn($"[{nameof(PlayerHeldItemChangedProcessor)}] Could not find player with session id: {packet.SessionId}.");
            return;
        }

        ItemsContainer inventory = player.Inventory;
        PlayerTool tool = item.GetComponent<PlayerTool>();

        // A player who changes what they hold no longer sprays the extinguisher they held before, even if the packet
        // saying they stopped was lost. Only this player's previous item: another player's extinguisher keeps spraying.
        Optional<NitroxId> previousItemId = remoteHeldItems.Applied(packet.SessionId, packet.ItemId);
        if (previousItemId.HasValue)
        {
            fireExtinguishers.StopUsing(previousItemId.Value);
        }

        // Copied from QuickSlots
        switch (packet.Type)
        {
            case PlayerHeldItemChanged.ChangeType.DRAW_AS_TOOL:
                Validate.IsTrue(tool);
                ModelPlug.PlugIntoSocket(tool, player.ItemAttachPoint);
                Utils.SetLayerRecursively(item, viewModelLayer);
                if (tool.mainCollider)
                {
                    tool.mainCollider.enabled = false;
                }
                tool.GetComponent<Rigidbody>().isKinematic = true;
                if (tool.TryGetComponent(out Floater floater))
                {
                    floater.collider.enabled = false;
                }
                item.SetActive(true);
                tool.SetHandIKTargetsEnabled(true);
                SafeAnimator.SetBool(player.ArmsController.GetComponent<Animator>(), $"holding_{tool.animToolName}", true);
                player.AnimationController["using_tool_first"] = packet.IsFirstTime != null;
                player.SetHeldTool(tool);

                if (item.TryGetComponent(out FPModel fpModelDraw)) //FPModel needs to be updated
                {
                    fpModelDraw.OnEquip(null, null);
                }
                SetToolAnimatorCullingMode(tool, AnimatorCullingMode.AlwaysAnimate);
                break;

            case PlayerHeldItemChanged.ChangeType.HOLSTER_AS_TOOL:
                Validate.IsTrue(tool);
                item.SetActive(false);
                Utils.SetLayerRecursively(item, defaultLayer);
                if (tool.mainCollider)
                {
                    tool.mainCollider.enabled = true;
                }
                tool.GetComponent<Rigidbody>().isKinematic = false;
                if (tool.TryGetComponent(out floater))
                {
                    floater.collider.enabled = true;
                }
                pickupable.Reparent(inventory.tr);
                SafeAnimator.SetBool(player.ArmsController.GetComponent<Animator>(), $"holding_{tool.animToolName}", false);
                player.AnimationController["using_tool_first"] = false;
                if (player.HeldTool == tool)
                {
                    player.SetHeldTool(null);
                }

                if (item.TryGetComponent(out FPModel fpModelHolster)) //FPModel needs to be updated
                {
                    fpModelHolster.OnUnequip(null, null);
                }
                SetToolAnimatorCullingMode(tool, AnimatorCullingMode.CullUpdateTransforms);
                break;

            // inventoryItem.item is the pickupable itself; an item held without being in an inventory (the Mobile
            // Vehicle Bay) has no inventoryItem (upstream pull request 2891)
            case PlayerHeldItemChanged.ChangeType.DRAW_AS_ITEM:
                pickupable.Reparent(player.ItemAttachPoint);
                pickupable.SetVisible(true);
                Utils.SetLayerRecursively(item, viewModelLayer);
                break;

            case PlayerHeldItemChanged.ChangeType.HOLSTER_AS_ITEM:
                pickupable.Reparent(inventory.tr);
                pickupable.SetVisible(false);
                Utils.SetLayerRecursively(item, defaultLayer);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(packet.Type));
        }
    }

    /// <remarks>
    ///     QuickSlots searches the tool before switching it on and after switching it off, when a search without inactive
    ///     objects finds no animator on a tool stored switched off; here the search runs after the switch and includes inactive objects, such as the view model
    ///     FPModel switches.
    /// </remarks>
    private static void SetToolAnimatorCullingMode(PlayerTool tool, AnimatorCullingMode cullingMode)
    {
        foreach (Animator animator in tool.GetComponentsInChildren<Animator>(true))
        {
            animator.cullingMode = cullingMode;
        }

        if (tool.TryGetComponent(out FPModel fpModel) && fpModel.viewModel)
        {
            foreach (Animator animator in fpModel.viewModel.GetComponentsInChildren<Animator>(true))
            {
                animator.cullingMode = cullingMode;
            }
        }
    }

    private void SetupLayers()
    {
        defaultLayer = LayerMask.NameToLayer("Default");
        viewModelLayer = LayerMask.NameToLayer("Viewmodel");
    }
}

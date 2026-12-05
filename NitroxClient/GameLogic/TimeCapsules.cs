using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Extensions;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;
using Object = UnityEngine.Object;

namespace NitroxClient.GameLogic;

/// <summary>
///     The rocket's time capsule the players fill together, and the ones found in the world. The game's single
///     PlayerTimeCapsule takes the id of the shown rocket's <see cref="PlayerTimeCapsuleEntity" /> (<see cref="Show" />).
///     A found capsule shows the online service's first answer (<see cref="TimeCapsuleMetadata" />).
/// </summary>
public class TimeCapsules
{
    private readonly IPacketSender packetSender;
    private readonly Entities entities;
    private readonly EntityMetadataManager entityMetadataManager;
    private readonly ItemSources itemSources;

    // To be submitted once its content has arrived
    private NitroxId? submitWhenShown;

    public TimeCapsules(IPacketSender packetSender, Entities entities, EntityMetadataManager entityMetadataManager, ItemSources itemSources)
    {
        this.packetSender = packetSender;
        this.entities = entities;
        this.entityMetadataManager = entityMetadataManager;
        this.itemSources = itemSources;
    }

    // Nobody sends us a spawn of our own rocket's capsule, so the game's capsule takes its id here
    public static PlayerTimeCapsuleEntity CreateRocketCapsule(GameObject rocketObject, NitroxId rocketId)
    {
        PlayerTimeCapsuleEntity capsuleEntity = new(new NitroxId(), rocketId, null);
        RocketTimeCapsule.Attach(rocketObject, capsuleEntity.Id);
        TakeCapsule(capsuleEntity.Id);
        return capsuleEntity;
    }

    public static void RegisterRocketCapsule(PlayerTimeCapsuleEntity capsuleEntity)
    {
        if (!NitroxEntity.TryGetObjectFrom(capsuleEntity.ParentId, out GameObject rocketObject))
        {
            Log.Error($"[{nameof(TimeCapsules)}] Could not find the rocket {capsuleEntity.ParentId} of the time capsule {capsuleEntity.Id}");
            return;
        }

        RocketTimeCapsule rocketCapsule = RocketTimeCapsule.Attach(rocketObject, capsuleEntity.Id);
        rocketCapsule.HasText = capsuleEntity.Metadata is PlayerTimeCapsuleMetadata { Text: { Length: > 0 } };
        rocketCapsule.HasItems = capsuleEntity.ChildEntities.Count > 0;
    }

    internal static bool MustSwap(NitroxId? shownId, NitroxId capsuleId)
    {
        return !capsuleId.Equals(shownId);
    }

    /// <summary>
    ///     When the game's capsule showed another rocket's, that one is put away and the server is asked for the content.
    /// </summary>
    /// <returns>True when the capsule showed this rocket's capsule already.</returns>
    public bool Show(RocketTimeCapsule rocketCapsule)
    {
        PlayerTimeCapsule capsule = PlayerTimeCapsule.main;
        if (!capsule)
        {
            return false;
        }

        capsule.TryGetNitroxId(out NitroxId? shownId);
        if (!MustSwap(shownId, rocketCapsule.CapsuleId))
        {
            return true;
        }

        PutAway(capsule, shownId);
        NitroxEntity.SetNewId(capsule.gameObject, rocketCapsule.CapsuleId);
        packetSender.Send(new PlayerTimeCapsuleContentRequest(rocketCapsule.CapsuleId));
        return false;
    }

    public void ShowCapsuleOfRocket(Component cockpitPart)
    {
        RocketTimeCapsule rocketCapsule = cockpitPart.GetComponentInParent<RocketTimeCapsule>();
        if (rocketCapsule)
        {
            Show(rocketCapsule);
        }
    }

    /// <summary>
    ///     When the game's capsule showed another rocket's, the submit waits for the launching rocket's content.
    /// </summary>
    public void SubmitCapsuleOfRocket(GameObject rocketObject)
    {
        RocketTimeCapsule rocketCapsule = rocketObject.GetComponent<RocketTimeCapsule>();
        if (!rocketCapsule || Show(rocketCapsule))
        {
            PlayerTimeCapsule.main.Submit(null);
            return;
        }
        submitWhenShown = rocketCapsule.CapsuleId;
    }

    public void ShowContent(PlayerTimeCapsuleContent content)
    {
        PlayerTimeCapsule capsule = PlayerTimeCapsule.main;
        // The player may have opened yet another rocket's capsule since asking
        if (!capsule || !capsule.TryGetNitroxId(out NitroxId? shownId) || MustSwap(shownId, content.CapsuleId))
        {
            return;
        }

        Optional<IEntityMetadataProcessor> textProcessor = entityMetadataManager.FromMetaData(content.Metadata);
        if (textProcessor.HasValue)
        {
            textProcessor.Value.ProcessMetadata(capsule.gameObject, content.Metadata);
        }

        // An item may still be where it was before it went into the capsule, e.g. in a remote player's inventory
        entities.CleanupExistingEntities(content.Items);
        CoroutineHost.StartCoroutine(ShowItems(content.CapsuleId, content.Items));
    }

    private IEnumerator ShowItems(NitroxId capsuleId, List<Entity> items)
    {
        // Objects destroyed by the cleanup are gone at the end of the frame
        yield return null;
        yield return entities.SpawnBatchAsync([.. items], true);

        PlayerTimeCapsule capsule = PlayerTimeCapsule.main;
        if (!capsule || !capsule.TryGetNitroxId(out NitroxId? shownId) || MustSwap(shownId, capsuleId))
        {
            yield break;
        }
        if (capsuleId.Equals(submitWhenShown))
        {
            submitWhenShown = null;
            capsule.Submit(null);
        }
    }

    // Locally only: on the server the items and text stay that capsule's
    private void PutAway(PlayerTimeCapsule capsule, NitroxId? shownId)
    {
        if (shownId != null)
        {
            foreach (RocketTimeCapsule rocketCapsule in Object.FindObjectsOfType<RocketTimeCapsule>())
            {
                if (shownId.Equals(rocketCapsule.CapsuleId))
                {
                    rocketCapsule.HasText = capsule.hasText;
                    rocketCapsule.HasItems = capsule.hasItems;
                }
            }
        }

        foreach (InventoryItem item in new List<InventoryItem>(capsule.container))
        {
            Pickupable pickupable = item.item;
            capsule.container.RemoveItem(pickupable, true);
            if (pickupable.TryGetNitroxId(out NitroxId? itemId))
            {
                entities.RemoveEntity(itemId);
            }
            Entities.DestroyObject(pickupable.gameObject);
        }
        capsule.text = "";
        capsule.title = "";
    }

    /// <returns>False when the game's own check applies: a single rocket, or the rocket whose capsule is shown.</returns>
    public bool TryGetPutAwayPreflight(RocketPreflightCheckManager preflightCheckManager, out bool complete)
    {
        complete = false;
        PlayerTimeCapsule capsule = PlayerTimeCapsule.main;
        RocketTimeCapsule rocketCapsule = preflightCheckManager.GetComponentInParent<RocketTimeCapsule>();
        if (!capsule || !rocketCapsule || preflightCheckManager.preflightChecks.Contains(PreflightCheck.TimeCapsule))
        {
            return false;
        }

        capsule.TryGetNitroxId(out NitroxId? shownId);
        if (!MustSwap(shownId, rocketCapsule.CapsuleId))
        {
            return false;
        }
        complete = IsReady(rocketCapsule.HasText, capsule.hasImage, rocketCapsule.HasItems);
        return true;
    }

    // As PlayerTimeCapsule.IsValid
    internal static bool IsReady(bool hasText, bool hasImage, bool hasItems)
    {
        return hasText && hasImage && hasItems;
    }

    /// <returns>The capsule's object, or null when there is none or it is another rocket's already.</returns>
    public static GameObject? TakeCapsule(NitroxId capsuleId)
    {
        PlayerTimeCapsule capsule = PlayerTimeCapsule.main;
        if (!capsule)
        {
            Log.Error($"[{nameof(TimeCapsules)}] The game has no time capsule to give the id {capsuleId}");
            return null;
        }

        capsule.TryGetNitroxId(out NitroxId? boundId);
        if (!CanTakeCapsule(boundId, capsuleId))
        {
            Log.Warn($"[{nameof(TimeCapsules)}] The time capsule already belongs to the rocket capsule {boundId}; the capsule {capsuleId} of another rocket is not shown");
            return null;
        }

        NitroxEntity.SetNewId(capsule.gameObject, capsuleId);
        return capsule.gameObject;
    }

    internal static bool CanTakeCapsule(NitroxId? boundId, NitroxId capsuleId)
    {
        return boundId == null || boundId.Equals(capsuleId);
    }

    public void BroadcastText(string text)
    {
        PlayerTimeCapsule capsule = PlayerTimeCapsule.main;
        // Opening the tab writes the stored text into its field again
        if (!capsule || capsule.text == text || !capsule.TryGetNitroxId(out NitroxId? capsuleId))
        {
            return;
        }

        // Stored before the game stores it, so that the extractor reads the new text
        capsule.text = text;
        entities.EntityMetadataChangedThrottled(capsule, capsuleId);
    }

    /// <summary>
    ///     Called instead of <see cref="TimeCapsule.Spawn" />. The answer is offered to the server, which keeps the first one for every client.
    /// </summary>
    public void OnServiceSpawned(TimeCapsule capsule, string instanceId, string contentId)
    {
        // Another client's answer arrived first
        if (capsule.spawned)
        {
            return;
        }

        capsule.Spawn(instanceId, contentId);
        if (capsule.TryGetNitroxId(out NitroxId? capsuleId))
        {
            entities.BroadcastMetadataUpdate(capsuleId, CreateMetadata(instanceId, contentId));
        }
    }

    /// <param name="serviceAnswered">False when the service could not be reached: nothing is offered then.</param>
    public void OnServiceDidNotSpawn(TimeCapsule capsule, bool serviceAnswered)
    {
        // Another client's answer arrived first
        if (capsule.spawned)
        {
            return;
        }

        if (serviceAnswered && capsule.TryGetNitroxId(out NitroxId? capsuleId))
        {
            entities.BroadcastMetadataUpdate(capsuleId, TimeCapsuleMetadata.Empty());
        }
        capsule.DoNotSpawn();
    }

    public static void ApplyKeptAnswer(TimeCapsule capsule, TimeCapsuleMetadata metadata)
    {
        // The game asks the service from TimeCapsule.Start(); a capsule with a kept answer needs no asking
        PlayerTimeCapsule playerTimeCapsule = PlayerTimeCapsule.main;
        if (playerTimeCapsule)
        {
            playerTimeCapsule.UnregisterSpawn(capsule);
        }

        if (!metadata.HasCapsule)
        {
            capsule.DoNotSpawn();
            return;
        }

        TimeCapsuleContentProvider.Set(metadata.ContentId, new TimeCapsuleContent
        {
            title = metadata.Title,
            text = metadata.Text,
            imageUrl = metadata.ImageUrl,
            items = metadata.Items.Select(ToGameItem).ToList(),
            isActive = true
        });
        capsule.Spawn(metadata.InstanceId, metadata.ContentId);
    }

    private static TimeCapsuleMetadata CreateMetadata(string instanceId, string contentId)
    {
        TimeCapsuleContentProvider.GetData(contentId, out string title, out string text, out string imageUrl);
        List<TimeCapsuleItem> items = TimeCapsuleContentProvider.GetItems(contentId) ?? [];
        return new TimeCapsuleMetadata(true, instanceId, contentId, title ?? "", text ?? "", imageUrl ?? "", items.Select(ToMetadataItem).ToList());
    }

    private static TimeCapsuleMetadata.Item ToMetadataItem(TimeCapsuleItem item)
    {
        return new TimeCapsuleMetadata.Item(item.techType.ToDto(), item.hasBattery, item.batteryType.ToDto(), item.batteryCharge);
    }

    private static TimeCapsuleItem ToGameItem(TimeCapsuleMetadata.Item item)
    {
        return new TimeCapsuleItem
        {
            techType = item.TechType.ToUnity(),
            hasBattery = item.HasBattery,
            batteryType = item.BatteryType.ToUnity(),
            batteryCharge = item.BatteryCharge
        };
    }

    public void BroadcastCollected(TimeCapsule timeCapsule)
    {
        string contentId = timeCapsule.id;
        if (string.IsNullOrEmpty(contentId))
        {
            return;
        }

        // Two players who open the capsule at the same moment would both get its items: the server gives them to one
        List<TimeCapsuleItem> items = TimeCapsuleContentProvider.GetItems(contentId);
        if (items is { Count: > 0 } && timeCapsule.TryGetNitroxId(out NitroxId capsuleId))
        {
            itemSources.ExpectAny(ItemSourceUse.PICKUP, capsuleId, "capsule", items.Count);
        }

        // Only this client fetched the content, from the online service
        TimeCapsuleContentProvider.GetData(contentId, out string title, out string text, out string imageUrl);
        packetSender.Send(new TimeCapsuleCollected(new CollectedTimeCapsule(contentId, title, text, imageUrl)));
    }

    public void AddCollected(CollectedTimeCapsule collected, bool verbose)
    {
        if (string.IsNullOrEmpty(collected.Id))
        {
            return;
        }

        // Content we fetched ourselves is kept: it also lists the items
        if (!TimeCapsuleContentProvider.GetData(collected.Id, out _, out _, out _))
        {
            TimeCapsuleContentProvider.Set(collected.Id, new TimeCapsuleContent
            {
                title = collected.Title,
                text = collected.Text,
                imageUrl = collected.ImageUrl,
                items = [],
                isActive = true
            });
        }

        // The entry is made from the content, which only this packet and the initial sync bring
        using (PacketSuppressor<PDAEncyclopediaEntryAdd>.Suppress())
        {
            PDAEncyclopedia.AddTimeCapsule(collected.Id, verbose);
        }
    }

    public void RestoreCollected(IEnumerable<CollectedTimeCapsule> collectedCapsules)
    {
        foreach (CollectedTimeCapsule collected in collectedCapsules)
        {
            AddCollected(collected, false);
        }
    }
}

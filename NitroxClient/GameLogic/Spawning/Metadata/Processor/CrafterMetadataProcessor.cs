using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.Extensions;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class CrafterMetadataProcessor : EntityMetadataProcessor<CrafterMetadata>
{
    // small increase to prevent this player from swiping item from remote player
    public const float ANTI_GRIEF_DURATION_BUFFER = 0.2f;

    public override void ProcessMetadata(GameObject gameObject, CrafterMetadata metadata)
    {
        CrafterLogic crafterLogic = gameObject.RequireComponentInChildren<CrafterLogic>(true);
        StopLocalTake(crafterLogic);

        if (metadata.TechType == NitroxTechType.None || metadata.Amount == 0)
        {
            EnsureCrafterReset(gameObject, crafterLogic);
        }
        else
        {
            SpawnItemInCrafter(gameObject, crafterLogic, metadata);
        }
    }

    /// <summary>
    ///     CrafterLogic.TryPickupAsync takes one item after another until numCrafted is 0. The server's state (its correction
    ///     of a refused take, or another player's take) sets numCrafted again, which would keep it taking items nobody
    ///     announced to the server: the take running here ends at what the server says is left.
    /// </summary>
    private static void StopLocalTake(CrafterLogic crafterLogic)
    {
        if (!crafterLogic.pickingUp)
        {
            return;
        }
        if (crafterLogic.pickupRoutine != null)
        {
            crafterLogic.StopCoroutine(crafterLogic.pickupRoutine);
        }
        crafterLogic.pickingUp = false;
    }

    private static void EnsureCrafterReset(GameObject gameObject, CrafterLogic crafterLogic)
    {
        crafterLogic.ResetCrafter();
        SetCrafterState(gameObject, false);
    }

    private static void SpawnItemInCrafter(GameObject gameObject, CrafterLogic crafterLogic, CrafterMetadata metadata)
    {
        float elapsedFromStart = DayNightCycle.main.timePassedAsFloat - metadata.StartTime;

        // If a craft started way in the past, set duration to 0.01 (the craft function will not work with 0)
        // Keeping track of both the duration and start time allows us to solve use-cases such as reloading
        // when an item is being crafted or not picked up yet. 
        float duration = Mathf.Max(metadata.Duration - elapsedFromStart + ANTI_GRIEF_DURATION_BUFFER, 0.01f);

        crafterLogic.linkedIndex = metadata.LinkedIndex;
        if (metadata.LinkedIndex == -1)
        {
            crafterLogic.Craft(metadata.TechType.ToUnity(), duration);
            // The craft began when its crafter started it, in every game: its result is named by that moment when it is
            // taken (see Fabricators.TakingResult), and its progress shows how much of it has passed
            crafterLogic.timeCraftingBegin = metadata.StartTime;
            SetCrafterState(gameObject, true);
        }
        else
        {
            // Ensure craft is finished and has the right data
            crafterLogic.craftingTechType = metadata.TechType.ToUnity();
            crafterLogic.timeCraftingBegin = metadata.StartTime;
            crafterLogic.timeCraftingEnd = DayNightCycle.main.timePassedAsFloat;
            crafterLogic.NotifyChanged(crafterLogic.currentTechType);
            crafterLogic.NotifyProgress(1f);
        }
        // Override this value in case some of the crafted items were already picked up
        crafterLogic.numCrafted = metadata.Amount;
    }

    private static void SetCrafterState(GameObject gameObject, bool crafting)
    {
        if (TryFindGhostCrafter(gameObject, out GhostCrafter ghostCrafter))
        {
            ghostCrafter.state = crafting;
        }
    }

    private static bool TryFindGhostCrafter(GameObject gameObject, out GhostCrafter ghostCrafter)
    {
        if (gameObject.TryGetComponentInChildren(out ghostCrafter, true))
        {
            return true;
        }

        if (!gameObject.TryGetComponent(out CrafterLogic crafterLogic))
        {
            return false;
        }

        Base parentBase = gameObject.GetComponentInParent<Base>();
        if (!parentBase)
        {
            return false;
        }

        foreach (GhostCrafter crafter in parentBase.GetComponentsInChildren<GhostCrafter>(true))
        {
            if (crafter._logic == crafterLogic)
            {
                ghostCrafter = crafter;
                return true;
            }
        }

        return false;
    }
}

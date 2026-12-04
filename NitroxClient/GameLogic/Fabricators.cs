using System.Collections.ObjectModel;
using System.Globalization;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     A fabricator runs one craft at a time for everybody: a craft starts only on the client with its exclusive lock,
///     asked for when the menu opens and kept until the craft is done.
/// </summary>
public class Fabricators
{
    private readonly SimulationOwnership simulationOwnership;
    private readonly ItemSources itemSources;

    private bool startingHeldBackCraft;

    public Fabricators(SimulationOwnership simulationOwnership, ItemSources itemSources)
    {
        this.simulationOwnership = simulationOwnership;
        this.itemSources = itemSources;
    }

    // Opening the menu asks for the lock early, so that the craft the player then picks starts at once
    public void MenuOpenedChanged(GhostCrafter crafter, bool opened)
    {
        if (!crafter._logic || !crafter._logic.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        if (opened)
        {
            if (!simulationOwnership.HasExclusiveLock(id))
            {
                // The menu can close before the answer arrives (GhostCrafter.LateUpdate closes it out of range or power)
                simulationOwnership.RequestSimulationLock(new LockRequest<OpenedMenu>(id, SimulationLockType.EXCLUSIVE, MenuLockAnswered, new OpenedMenu(crafter)));
            }
        }
        else
        {
            GiveBackIfUnused(crafter, id);
        }
    }

    // Otherwise the craft starts once the lock has arrived, or not at all
    public bool MayCraft(GhostCrafter crafter, TechType techType, float duration)
    {
        if (startingHeldBackCraft || !crafter._logic || !crafter._logic.TryGetNitroxId(out NitroxId id) || simulationOwnership.HasExclusiveLock(id))
        {
            return true;
        }

        LockRequest<HeldBackCraft> request = new(id, SimulationLockType.EXCLUSIVE, StartHeldBackCraft, new HeldBackCraft(crafter, techType, duration));
        simulationOwnership.RequestSimulationLock(request);
        return false;
    }

    // CrafterLogic.TryPickup makes the result on every client that takes it, so it is announced with what was crafted when
    public void TakingResult(CrafterLogic crafterLogic)
    {
        if (crafterLogic.pickingUp || crafterLogic.craftingTechType == TechType.None || !crafterLogic.TryGetNitroxId(out NitroxId id))
        {
            return;
        }

        string craft = $"craft{crafterLogic.timeCraftingBegin.ToString("R", CultureInfo.InvariantCulture)}";
        ReadOnlyCollection<TechType> linkedItems = TechData.GetLinkedItems(crafterLogic.craftingTechType);
        TechType current = crafterLogic.linkedIndex == -1 || linkedItems == null || crafterLogic.linkedIndex >= linkedItems.Count
            ? crafterLogic.craftingTechType
            : linkedItems[crafterLogic.linkedIndex];

        // Named by how many were left when it was taken, the same on every client
        for (int left = crafterLogic.numCrafted; left > 0; left--)
        {
            itemSources.Expect(current, id, $"{craft}:{crafterLogic.linkedIndex}:{left}");
        }
        if (linkedItems != null)
        {
            for (int index = crafterLogic.linkedIndex + 1; index < linkedItems.Count; index++)
            {
                itemSources.Expect(linkedItems[index], id, $"{craft}:{index}:1");
            }
        }
    }

    private void StartHeldBackCraft(NitroxId id, bool lockAcquired, HeldBackCraft context)
    {
        GhostCrafter crafter = context.Crafter;
        if (!crafter)
        {
            return;
        }
        if (!lockAcquired)
        {
            ErrorMessage.AddMessage(Language.main.Get("Nitrox_FabricatorBusy"));
            return;
        }
        if (crafter._logic && !crafter._logic.inProgress && !crafter.HasCraftedItem())
        {
            startingHeldBackCraft = true;
            try
            {
                crafter.Craft(context.TechType, context.Duration);
            }
            finally
            {
                startingHeldBackCraft = false;
            }
        }
        // GhostCrafter.Craft starts nothing without power or ingredients, and the menu may have closed before the answer came
        GiveBackIfUnused(crafter, id);
    }

    private void MenuLockAnswered(NitroxId id, bool lockAcquired, OpenedMenu context)
    {
        if (lockAcquired && context.Crafter)
        {
            GiveBackIfUnused(context.Crafter, id);
        }
    }

    private void GiveBackIfUnused(GhostCrafter crafter, NitroxId id)
    {
        // Still needed while the menu is open (its close gives it back), a craft runs or its result waits
        bool inUse = crafter.opened || (crafter._logic && crafter._logic.inProgress) || crafter.HasCraftedItem();
        if (simulationOwnership.HasExclusiveLock(id) && !inUse)
        {
            simulationOwnership.RequestSimulationLock(id, SimulationLockType.TRANSIENT);
        }
    }

    private sealed class OpenedMenu(GhostCrafter crafter) : LockRequestContext
    {
        public GhostCrafter Crafter { get; } = crafter;
    }

    private sealed class HeldBackCraft(GhostCrafter crafter, TechType techType, float duration) : LockRequestContext
    {
        public GhostCrafter Crafter { get; } = crafter;
        public TechType TechType { get; } = techType;
        public float Duration { get; } = duration;
    }
}

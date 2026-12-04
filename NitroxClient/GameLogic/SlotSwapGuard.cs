using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Refuses swapping out an item a remote player put into a slot a moment ago: when two players fill the same empty
///     slot at once, the second drop would otherwise swap and take the first player's item.
/// </summary>
public static class SlotSwapGuard
{
    public const float SWAP_GUARD_SECONDS = 1f;

    public static void MarkArrived(GameObject item)
    {
        item.EnsureComponent<SlotArrival>().ArrivedAt = Time.unscaledTime;
    }

    public static bool RefusesSwap(InventoryItem occupant, InventoryItem incoming)
    {
        if (occupant == null || !occupant.item || occupant == incoming || !occupant.item.TryGetComponent(out SlotArrival arrival))
        {
            return false;
        }
        if (!RefusesSwap(arrival.ArrivedAt, Time.unscaledTime))
        {
            return false;
        }
        string itemName = Language.main.Get(occupant.item.GetTechType().AsString());
        ErrorMessage.AddMessage(Language.main.Get("Nitrox_SlotTakenFirst").Replace("{ITEM}", itemName));
        return true;
    }

    public static bool RefusesSwap(float? arrivedAt, float now)
    {
        return arrivedAt is { } at && now >= at && now - at < SWAP_GUARD_SECONDS;
    }
}

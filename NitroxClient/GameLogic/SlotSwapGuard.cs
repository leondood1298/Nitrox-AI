using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Keeps this game's player from swapping out an item another player put into a slot a moment ago.
///     <para>
///     Dropping an item on a filled slot (a charger, a reactor, a vehicle's or the Cyclops's modules, a decoy tube, a
///     battery slot) swaps the two in the game: the item that was there goes to the player. When two players fill the same
///     empty slot at the same moment, the other player's item can arrive here just before this player's drop, which then
///     takes the other player's item instead of losing the race: the server sees a player take it out and put their own
///     in, all allowed, and the first player's item ends up with the second. The server's "first one gets the slot" rule
///     only covers the drop that arrives second. A swap within <see cref="SWAP_GUARD_SECONDS" /> of the other item's
///     arrival is refused here instead: this player keeps their own item, as if the slot had been taken first.
///     </para>
/// </summary>
public static class SlotSwapGuard
{
    /// <summary>
    ///     Longer than an item takes to reach the other games, shorter than a player takes to see an item in a slot and
    ///     decide to swap it.
    /// </summary>
    public const float SWAP_GUARD_SECONDS = 1f;

    /// <summary>
    ///     Called when the server put an item into a slot in this game.
    /// </summary>
    public static void MarkArrived(GameObject item)
    {
        item.EnsureComponent<SlotArrival>().ArrivedAt = Time.unscaledTime;
    }

    /// <summary>
    ///     Whether this player's drop of <paramref name="incoming" /> on the slot holding <paramref name="occupant" /> must
    ///     not swap them. Tells the player so when it must not.
    /// </summary>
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

    /// <summary>
    ///     A swap is refused while the item in the slot arrived from another player less than
    ///     <see cref="SWAP_GUARD_SECONDS" /> ago.
    /// </summary>
    /// <param name="arrivedAt">When the item in the slot arrived from another player, or null if it did not.</param>
    public static bool RefusesSwap(float? arrivedAt, float now)
    {
        return arrivedAt is { } at && now >= at && now - at < SWAP_GUARD_SECONDS;
    }
}

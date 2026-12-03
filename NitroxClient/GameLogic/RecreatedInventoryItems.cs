using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     Items this game just sent to the server again as inventory items of an owner, before the game put them into that
///     owner's container (a battery or power cell taken out of a slot is sent when it leaves the slot). Their arrival in the
///     container is that same move: told again as a move, it would reach the other games while they still respawn the item,
///     and have them fail on an item they no longer know.
/// </summary>
public sealed class RecreatedInventoryItems
{
    private NitroxId? itemId;
    private NitroxId? ownerId;

    public void Remember(NitroxId item, NitroxId owner)
    {
        itemId = item;
        ownerId = owner;
    }

    /// <returns>True, once, if the item arriving in the owner's container is the one just sent there.</returns>
    public bool TakeArrival(NitroxId item, NitroxId owner)
    {
        if (itemId == null || !itemId.Equals(item) || !ownerId!.Equals(owner))
        {
            return false;
        }
        itemId = null;
        ownerId = null;
        return true;
    }
}

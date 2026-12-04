using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     An item we just sent again as an owner's inventory item (a battery leaving its slot) must not be sent as a move when it
///     arrives in the container: the other clients would still be respawning it.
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

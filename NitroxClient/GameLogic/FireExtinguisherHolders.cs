using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     FireExtinguisherHolder.TakeTankAsync makes the tank on every client that takes it; the server gives it to the first (see <see cref="ItemSources" />).
/// </summary>
public class FireExtinguisherHolders
{
    private readonly ItemSources itemSources;

    private readonly Dictionary<NitroxId, NitroxId> storedTanks = [];

    public FireExtinguisherHolders(ItemSources itemSources)
    {
        this.itemSources = itemSources;
    }

    // A new token per stored tank: the server still remembers a claim on the previous tank for a while
    internal static string TankToken(NitroxId? storedTankId) => storedTankId == null ? "tank" : $"tank:{storedTankId}";

    public void Clicking(FireExtinguisherHolder holder)
    {
        if (holder.hasTank && !holder.isTakeTankAsyncInProgress && holder.TryGetNitroxId(out NitroxId holderId))
        {
            itemSources.Expect(TechType.FireExtinguisher, holderId, TankToken(GetStoredTank(holderId)));
        }
    }

    public NitroxId? GetStoredTank(NitroxId holderId) => storedTanks.TryGetValue(holderId, out NitroxId tankId) ? tankId : null;

    public void SetStoredTank(NitroxId holderId, NitroxId? tankId)
    {
        if (tankId == null)
        {
            storedTanks.Remove(holderId);
            return;
        }
        storedTanks[holderId] = tankId;
    }
}

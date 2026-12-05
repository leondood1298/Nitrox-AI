using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     Reports a worn tank's oxygen, which is otherwise only sent when the tank is taken off.
/// </summary>
public class OxygenTanks
{
    private readonly Entities entities;

    public OxygenTanks(Entities entities)
    {
        this.entities = entities;
    }

    public void Changed(Oxygen oxygen, float previousOxygen)
    {
        // The player's own lungs are no item
        if (oxygen.isPlayer || !BatteryCharges.ShouldReport(previousOxygen, oxygen.oxygenAvailable, oxygen.oxygenCapacity) || !oxygen.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        if (!entities.SpawningEntities && entities.IsKnownEntity(id))
        {
            entities.EntityMetadataChanged(oxygen, id);
        }
    }

    public void AirBladderChanged(AirBladder airBladder, float previousOxygen)
    {
        if (!BatteryCharges.ShouldReport(previousOxygen, airBladder.oxygen, airBladder.oxygenCapacity) || !airBladder.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        if (!entities.SpawningEntities && entities.IsKnownEntity(id))
        {
            entities.EntityMetadataChanged(airBladder, id);
        }
    }
}

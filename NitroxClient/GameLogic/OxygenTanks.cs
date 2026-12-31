using System;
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
        if (oxygen.isPlayer || !ShouldReport(previousOxygen, oxygen.oxygenAvailable, oxygen.oxygenCapacity) || !oxygen.TryGetNitroxId(out NitroxId id))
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
        if (!ShouldReport(previousOxygen, airBladder.oxygen, airBladder.oxygenCapacity) || !airBladder.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        if (!entities.SpawningEntities && entities.IsKnownEntity(id))
        {
            entities.EntityMetadataChanged(airBladder, id);
        }
    }

    // Once per whole unit crossed, and when it becomes empty or full
    internal static bool ShouldReport(float previous, float current, float capacity)
    {
        if (previous == current)
        {
            return false;
        }
        return Math.Floor(previous) != Math.Floor(current) || current <= 0f || current >= capacity;
    }
}

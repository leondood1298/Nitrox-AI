using System;
using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

public class BatteryCharges
{
    private readonly Entities entities;

    public BatteryCharges(Entities entities)
    {
        this.entities = entities;
    }

    public void Changed(Battery battery, float previousCharge)
    {
        // Scanner Room camera batteries are synced by MapRoomCameraStates; their ids do not exist on the server
        if (!ShouldReport(previousCharge, battery.charge, battery.capacity) || battery.GetComponentInParent<MapRoomCamera>() || !battery.TryGetIdOrWarn(out NitroxId id))
        {
            return;
        }
        // Entities spawned while joining may have an id but are not ready for metadata updates yet
        if (!entities.SpawningEntities && entities.IsKnownEntity(id))
        {
            entities.EntityMetadataChanged(battery, id);
        }
    }

    // Once per whole unit crossed, and when it becomes empty or full
    public static bool ShouldReport(float previous, float current, float capacity)
    {
        if (previous == current)
        {
            return false;
        }
        return Math.Floor(previous) != Math.Floor(current) || current <= 0f || current >= capacity;
    }
}

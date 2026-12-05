using System.Linq;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Picked parts are synced as FruitPlant state, so plants without one (Creepvine, blood root...) get a FruitPlant that never grows anything back.
/// </summary>
public static class PickablePlants
{
    public static void Track(GameObject plant)
    {
        // An item (a Blood Oil lying around holds the model of its plant) is no plant
        if (plant.GetComponent<FruitPlant>() || plant.GetComponent<Pickupable>())
        {
            return;
        }
        PickPrefab[] parts = plant.GetComponentsInChildren<PickPrefab>(true).Where(part => IsTrackedPart(part.destroyOnPicked)).ToArray();
        if (parts.Length == 0)
        {
            return;
        }

        FruitPlant fruitPlant = plant.AddComponent<FruitPlant>();
        fruitPlant.fruitSpawnEnabled = false;
        fruitPlant.timeNextFruit = -1;
        fruitPlant.fruits = parts;
    }

    // A part that destroys itself when picked is removed with its object instead (PickPrefab_SetPickedState_Patch).
    public static bool IsTrackedPart(bool destroyOnPicked) => !destroyOnPicked;
}

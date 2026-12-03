using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using UnityEngine;

namespace NitroxClient.Extensions;

public static class PlanterExtensions
{
    /// <summary>
    ///     The planter whose plants <paramref name="container" /> holds. A planter's storage is a child of the planter,
    ///     except in a small alien containment: there it is a child of the <see cref="WaterPark" />, beside the planter
    ///     (prefab WaterPark: StorageRoot and planter under WaterPark). A large room's containment has its storage under each
    ///     of its two planters.
    /// </summary>
    public static bool TryGetPlanter(this ItemsContainer container, [NotNullWhen(true)] out Planter? planter)
    {
        Transform parent = container.tr ? container.tr.parent : null;
        if (!parent)
        {
            planter = null;
            return false;
        }
        if (parent.TryGetComponent(out planter))
        {
            return true;
        }
        if (parent.TryGetComponent(out WaterPark waterPark) && waterPark.planter)
        {
            planter = waterPark.planter;
            return true;
        }
        planter = null;
        return false;
    }

    /// <summary>
    /// Returns <c>true</c> with <paramref name="ownerNitroxId"/> being the NitroxId of the entity responsible for the planter if it can be found.
    /// Else returns <c>false</c>.
    /// </summary>
    public static bool TryGetOwnerNitroxId(this Planter planter, [NotNullWhen(true)] out NitroxId? ownerNitroxId)
    {
        if (!planter)
        {
            Log.Error("Tried getting owner NitroxId of null planter");
            ownerNitroxId = null;
            return false;
        }

        // Multiple cases:
        // 1. outdoor planter, it is responsible for itself
        if (!planter.isIndoor)
        {
            return planter.TryGetNitroxId(out ownerNitroxId);
        }

        switch (planter.environment)
        {
            // 2. indoor planter, not in waterpark, the SubRoot (Base or Cyclops) is responsible
            case Planter.PlantEnvironment.Air:
                if (planter.TryGetComponentInParent(out SubRoot parentSubRoot))
                {
                    return parentSubRoot.TryGetNitroxId(out ownerNitroxId);
                }
                break;

            // 3. indoor planter, in waterpark, the water park is responsible
            case Planter.PlantEnvironment.Water:
                if (planter.TryGetComponentInParent(out WaterPark waterPark))
                {
                    return waterPark.TryGetNitroxId(out ownerNitroxId);
                }
                break;
        }

        ownerNitroxId = null;
        return false;
    }
}

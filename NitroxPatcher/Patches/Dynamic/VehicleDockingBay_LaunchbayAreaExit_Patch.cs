using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A vehicle whose docking the server refused may try that bay again once it has left the bay's area.
/// </summary>
public sealed partial class VehicleDockingBay_LaunchbayAreaExit_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((VehicleDockingBay t) => t.LaunchbayAreaExit(default(GameObject)));

    public static void Postfix(VehicleDockingBay __instance, GameObject nearby)
    {
        Vehicle vehicle = nearby ? UWE.Utils.GetComponentInHierarchy<Vehicle>(nearby) : null;
        if (vehicle)
        {
            Resolve<Vehicles>().LeftBayArea(vehicle, __instance);
        }
    }
}

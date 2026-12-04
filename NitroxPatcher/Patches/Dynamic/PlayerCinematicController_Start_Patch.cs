using System.Reflection;
using Nitrox.Model.Helper;
using Nitrox.Model.Logger;
using NitroxClient.Extensions;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using NitroxClient.MonoBehaviours.Overrides;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class PlayerCinematicController_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PlayerCinematicController t) => t.Start());

    public static void Postfix(PlayerCinematicController __instance)
    {
        if (!__instance.TryGetComponentInParent(out NitroxEntity component, includeInactive: true))
        {
            // A vehicle being spawned has its controllers registered on its root already (VehicleEntitySpawner) and
            // gets its id there a few frames after this Start; registering again is a no-op
            if (__instance.TryGetComponentInParent(out MultiplayerCinematicReference spawnedVehicleReference, includeInactive: true))
            {
                spawnedVehicleReference.AddController(__instance);
            }
            else if (__instance.GetRootParent().gameObject.name != "__LIGHTMAPPED_PREFAB__")
            {
                Log.Warn($"[PlayerCinematicController_Start_Patch] - No NitroxEntity for \"{__instance.gameObject.GetFullHierarchyPath()}\" found!");
            }
        }
        // Beds and benches are synced by their own packets (bed animations, BenchChanged). Registering them here as
        // well would play the same animation twice on other players.
        else if (!component.gameObject.GetComponent<Bed>() && !MultiplayerBench.IsBenchCinematic(__instance))
        {
            component.gameObject.EnsureComponent<MultiplayerCinematicReference>().AddController(__instance);
        }
    }
}

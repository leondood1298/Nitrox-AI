using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Vehicle_OnKill_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Vehicle t) => t.OnKill());

    public static void Prefix(Vehicle __instance)
    {
        if (__instance.TryGetIdOrWarn(out NitroxId id))
        {
            bool simulatedHere = Resolve<SimulationOwnership>().HasAnyLockType(id);
            // Why a vehicle left the world: the server logs who removed it, this game why ([VDK1] in both)
            CrushDamage crushDamage = __instance.GetComponent<CrushDamage>();
            string crushDepth = crushDamage ? crushDamage.crushDepth.ToString("0") : "-";
            bool pilotedHere = Player.main && Player.main.GetVehicle() == __instance;
            string broadcast = simulatedHere ? "broadcasting its destruction" : "not broadcast";
            Log.Info($"[VDK1] Vehicle {id} {__instance.GetType().Name} killed in this game: simulated here {simulatedHere}, piloted here {pilotedHere}, at {__instance.transform.position} (depth {-__instance.transform.position.y:0}, crush depth {crushDepth}), health {__instance.liveMixin.health:0.#}, last hit applied here {Resolve<LiveMixinManager>().LastAppliedVehicleHit}, {broadcast}");
            if (simulatedHere)
            {
                Resolve<SimulationOwnership>().StopSimulatingEntity(id);
                Resolve<Vehicles>().BroadcastDestroyedVehicle(id);
            }
        }
        foreach (RemotePlayerIdentifier identifier in __instance.GetComponentsInChildren<RemotePlayerIdentifier>(true))
        {
            identifier.RemotePlayer.ResetStates();
        }
    }
}

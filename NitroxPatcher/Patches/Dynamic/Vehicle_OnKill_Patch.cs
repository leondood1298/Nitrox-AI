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
            // The server logs who removed the vehicle, we log why
            CrushDamage crushDamage = __instance.GetComponent<CrushDamage>();
            string crushDepth = crushDamage ? crushDamage.crushDepth.ToString("0") : "-";
            bool pilotedHere = Player.main && Player.main.GetVehicle() == __instance;
            string broadcast = simulatedHere ? "broadcasting its destruction" : "not broadcast";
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

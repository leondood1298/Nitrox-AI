using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The bay's <see cref="DockedVehicleHandTarget" /> click reaches this only after all the game's checks passed, so the
///     undocking is sent here rather than at the click, which the game may still ignore.
/// </summary>
public sealed partial class VehicleDockingBay_OnUndockingStart_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((VehicleDockingBay t) => t.OnUndockingStart());

    public static void Prefix(VehicleDockingBay __instance)
    {
        DockedVehicleHandTarget_OnHandClick_Patch.UndockingStarted = true;
        Vehicle vehicle = __instance.GetDockedVehicle();
        if (!vehicle || !vehicle.TryGetIdOrWarn(out NitroxId vehicleId) || !__instance.TryGetIdOrWarn(out NitroxId dockId))
        {
            return;
        }
        Vehicles.EngagePlayerMovementSuppressor(vehicle);
        Resolve<IPacketSender>().Send(new VehicleUndocking(vehicleId, dockId, Resolve<IMultiplayerSession>().Reservation.SessionId, true));
    }
}

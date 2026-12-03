using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Tells the server of an undocking at the moment this game has committed to it. The game's only way to start an undocking
///     is a click on the bay's <see cref="DockedVehicleHandTarget" />, which reaches this method only after every one of the
///     game's checks passed (clearance below the bay, a valid hand target, no cinematic still playing, the held item put
///     away). Announcing it earlier, at the click, made the server free the bay for clicks the game then ignored (for
///     example during the docking's own climb-out cinematic).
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

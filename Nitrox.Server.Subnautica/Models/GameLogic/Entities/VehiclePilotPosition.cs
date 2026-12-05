using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// A pilot is kept above the vehicle, as one rejoining at the vehicle's position would be inside the hull without being seated
internal static class VehiclePilotPosition
{
    internal const float HEIGHT_ABOVE_VEHICLE = 3.5f;

    public static NitroxVector3 BesideVehicle(NitroxVector3 vehiclePosition)
    {
        return new NitroxVector3(vehiclePosition.X, vehiclePosition.Y + HEIGHT_ABOVE_VEHICLE, vehiclePosition.Z);
    }
}

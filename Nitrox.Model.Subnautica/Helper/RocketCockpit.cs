using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.Helper;

// Shared by the server, which allows the launch, and each client, which decides whether the local player takes part
public static class RocketCockpit
{
    // Around the "AtmosphereVolume" child in the middle of the cockpit (stage 3)
    public const float RADIUS = 5.55f;

    // Generous: only refuses a centre that cannot belong to this rocket at all
    public const float MAX_DISTANCE_FROM_ROCKET = 100f;

    public static bool IsAboard(NitroxVector3 cockpitCenter, NitroxVector3 playerPosition)
    {
        return NitroxVector3.Distance(cockpitCenter, playerPosition) <= RADIUS;
    }

    public static bool CanBeCockpitOf(NitroxVector3 rocketPosition, NitroxVector3 cockpitCenter)
    {
        return NitroxVector3.Distance(rocketPosition, cockpitCenter) <= MAX_DISTANCE_FROM_ROCKET;
    }
}

namespace NitroxClient.GameLogic.FMOD;

// Sounds a remote player's client plays only for itself, such as splashing through the surface
public static class RemotePlayerSoundRules
{
    public const float SURFACE_LEVEL = 0f;

    public const float SPLASH_INTERVAL = 1f;

    public static bool CrossedSurface(float previousY, float currentY) =>
        (previousY < SURFACE_LEVEL && currentY >= SURFACE_LEVEL) || (previousY >= SURFACE_LEVEL && currentY < SURFACE_LEVEL);

    public static bool ShouldSplash(float previousY, float currentY, bool insideSubOrVehicle, float timeSinceLastSplash) =>
        !insideSubOrVehicle && timeSinceLastSplash >= SPLASH_INTERVAL && CrossedSurface(previousY, currentY);
}

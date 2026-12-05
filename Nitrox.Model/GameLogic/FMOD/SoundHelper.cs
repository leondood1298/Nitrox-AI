using Nitrox.Model.Helper;

namespace Nitrox.Model.GameLogic.FMOD;

public static class SoundHelper
{
    /// <summary>
    ///     Volume calculation based on <paramref name="distance"/>, <paramref name="radius"/> and max <paramref name="volume"/> (not 100% realistic)
    /// </summary>
    public static float CalculateVolume(float distance, float radius, float volume)
    {
        if (distance >= 0f && distance < radius)
        {
            return Mathf.Clamp01((1f - distance / radius) * volume);
        }
        return 0f;
    }

    /// <summary>
    ///     A replayed non-positional sound would play at full volume anywhere, so it is faded over its whitelist radius.
    /// </summary>
    public static bool FadesByReplayDistance(bool eventExists, bool is3D, float whitelistRadius) => eventExists && !is3D && whitelistRadius > 0f;
}

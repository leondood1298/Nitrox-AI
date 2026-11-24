namespace Nitrox.Model.Serialization;

/// <summary>
///     Layout version of a saved world, kept in Version.json. A world of another format is refused rather than half-understood.
/// </summary>
public static class NitroxSaveFormat
{
    // Increment whenever saved data changes so that worlds saved before can no longer be read correctly.
    public const int CURRENT = 2;

    public const int OLDEST_READABLE = 1;

    public const int UNKNOWN = 0;

    public static bool CanRead(int worldFormat) => worldFormat is >= OLDEST_READABLE and <= CURRENT;

    public static string? DescribeMismatch(string worldName, int worldFormat)
    {
        if (CanRead(worldFormat))
        {
            return null;
        }
        string age = worldFormat < OLDEST_READABLE ? "an older" : "a newer";
        return $"The world \"{worldName}\" was saved by {age} build of Nitrox (save format {worldFormat}; this build reads save formats {OLDEST_READABLE} to {CURRENT}). It cannot be loaded and will not be converted. Its backups were saved in that format too. Open it with the build that saved it.";
    }
}

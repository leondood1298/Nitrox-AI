namespace Nitrox.Server.Subnautica.Models.Serialization.World;

internal sealed class WorldLoadException(string message) : StartupFailureException(message, WORLD_LOAD_FAILED);

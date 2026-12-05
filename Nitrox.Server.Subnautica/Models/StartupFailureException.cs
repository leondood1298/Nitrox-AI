using Nitrox.Model.Constants;

namespace Nitrox.Server.Subnautica.Models;

// The message is meant for the user as it is; the server stops without a stack trace
internal class StartupFailureException(string message, int exitCode) : Exception(message)
{
    public const int WORLD_LOAD_FAILED = ServerExitCodes.WORLD_LOAD_FAILED;
    public const int PORT_UNAVAILABLE = ServerExitCodes.PORT_UNAVAILABLE;
    public const int WORLD_IN_USE = ServerExitCodes.WORLD_IN_USE;

    public int ExitCode { get; } = exitCode;
}

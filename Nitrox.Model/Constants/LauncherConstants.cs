using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Nitrox.Model.Constants;

public static class LauncherConstants
{
    public const string GRPC_LISTEN_PORT_TEMP_FILE_NAME = "nitrox-launcher-grpc-port.txt";
    public const string GRPC_NAMED_PIPE_NAME = "nitrox-launcher";

    // Carries the installation folder so two installations do not share one pipe and take each other's servers.
    public static string GetNamedPipeName(string installationFolder) => $"{GRPC_NAMED_PIPE_NAME}-{GetInstallationId(installationFolder)}";

    public static string GetConnectionFileName(string installationFolder) => $"{Path.GetFileNameWithoutExtension(GRPC_LISTEN_PORT_TEMP_FILE_NAME)}-{GetInstallationId(installationFolder)}.txt";

    public static string GetInstallationId(string installationFolder)
    {
        string normalized = Path.GetFullPath(installationFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
        using SHA256 sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(normalized));
        return BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
    }
}

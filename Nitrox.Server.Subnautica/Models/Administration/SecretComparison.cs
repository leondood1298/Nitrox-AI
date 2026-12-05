using System.Security.Cryptography;
using System.Text;

namespace Nitrox.Server.Subnautica.Models.Administration;

// Constant time, so timing replies does not reveal the password letter by letter
internal static class SecretComparison
{
    public static bool AreEqual(string? typed, string? stored)
    {
        byte[] typedHash = SHA256.HashData(Encoding.UTF8.GetBytes(typed ?? ""));
        byte[] storedHash = SHA256.HashData(Encoding.UTF8.GetBytes(stored ?? ""));
        return CryptographicOperations.FixedTimeEquals(typedHash, storedHash);
    }
}

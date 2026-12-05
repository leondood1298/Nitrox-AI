using System.Security.Cryptography;
using System.Text;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     A player's name is tied to the public key their client proved the first time it joined. Only the public half is kept.
/// </summary>
internal static class PlayerIdentityKey
{
    public static bool Matches(string? storedPublicKey, string? presentedPublicKey)
    {
        if (storedPublicKey == null)
        {
            return true;
        }
        if (presentedPublicKey == null)
        {
            return false;
        }
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(storedPublicKey), Encoding.ASCII.GetBytes(presentedPublicKey));
    }
}

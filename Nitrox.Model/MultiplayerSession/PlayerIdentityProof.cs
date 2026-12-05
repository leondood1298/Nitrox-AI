using System;
using System.Security.Cryptography;
using System.Text;

namespace Nitrox.Model.MultiplayerSession;

/// <summary>
///     A client keeps one RSA key pair per world and on every join signs a fresh server challenge with the world's identity,
///     so a signature cannot be reused and a server announcing another world's identity gets nothing the real server accepts.
///     PKCS#1 v1.5 with SHA-256, as the game's Mono runtime can sign with it (RSACryptoServiceProvider.SignHash).
/// </summary>
public static class PlayerIdentityProof
{
    public const int KEY_SIZE_BITS = 2048;

    public const int CHALLENGE_LENGTH = 32;

    private const string MESSAGE_PREFIX = "Nitrox player identity v1";
    private const char PUBLIC_KEY_SEPARATOR = ':';

    public static byte[] BuildMessage(string worldIdentity, string challenge)
    {
        return Encoding.UTF8.GetBytes($"{MESSAGE_PREFIX}\n{worldIdentity ?? ""}\n{challenge ?? ""}");
    }

    public static string FormatPublicKey(RSAParameters parameters)
    {
        return $"{Convert.ToBase64String(parameters.Modulus)}{PUBLIC_KEY_SEPARATOR}{Convert.ToBase64String(parameters.Exponent)}";
    }

    public static bool TryParsePublicKey(string publicKey, out RSAParameters parameters)
    {
        parameters = default;
        if (string.IsNullOrEmpty(publicKey))
        {
            return false;
        }
        string[] parts = publicKey.Split(PUBLIC_KEY_SEPARATOR);
        if (parts.Length != 2)
        {
            return false;
        }
        try
        {
            byte[] modulus = Convert.FromBase64String(parts[0]);
            byte[] exponent = Convert.FromBase64String(parts[1]);
            // A smaller key could be broken; a larger one is not what any client makes.
            if (modulus.Length != KEY_SIZE_BITS / 8 || exponent.Length is < 1 or > 4)
            {
                return false;
            }
            parameters = new RSAParameters { Modulus = modulus, Exponent = exponent };
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool Verify(string publicKey, string signature, string worldIdentity, string challenge)
    {
        if (string.IsNullOrEmpty(signature) || string.IsNullOrEmpty(challenge) || !TryParsePublicKey(publicKey, out RSAParameters parameters))
        {
            return false;
        }
        try
        {
            byte[] signatureBytes = Convert.FromBase64String(signature);
            using RSA rsa = RSA.Create();
            rsa.ImportParameters(parameters);
            return rsa.VerifyData(BuildMessage(worldIdentity, challenge), signatureBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }
}

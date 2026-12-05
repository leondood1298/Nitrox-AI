using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Nitrox.Model.MultiplayerSession;
using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerPreferences;

/// <summary>
///     The key pair a server ties the player's name to (<see cref="PlayerIdentityProof" />), one per world identity. Only the
///     public half and a signature over the server's challenge leave this client.
/// </summary>
public static class PlayerKeys
{
    private const string KEY_PREF_PREFIX = "NITROX_PLAYER_KEY_";

    public sealed class Proof
    {
        public string PublicKey { get; }
        public string Signature { get; }

        public Proof(string publicKey, string signature)
        {
            PublicKey = publicKey;
            Signature = signature;
        }
    }

    // Making an RSA key on Mono can take seconds, so it runs off the main thread; Unity allows preferences only on the main thread
    public static IEnumerator ProveAsync(string worldIdentity, string challenge, Action<Proof> done)
    {
        string prefName = GetPrefName(worldIdentity);
        string stored = PlayerPrefs.GetString(prefName, string.Empty);
        Task<(string PrivateKeyXml, Proof Proof)> work = Task.Run(() => Prove(stored, worldIdentity, challenge));
        while (!work.IsCompleted)
        {
            yield return null;
        }
        if (work.IsFaulted || work.IsCanceled)
        {
            Log.Error(work.Exception, "Could not make or use the player key");
            done(null);
            yield break;
        }
        if (work.Result.PrivateKeyXml != stored)
        {
            if (!string.IsNullOrEmpty(stored))
            {
                Log.Warn("The stored player key for this world is unreadable, made a new one. The server will refuse the name until an admin runs forgetkey.");
            }
            PlayerPrefs.SetString(prefName, work.Result.PrivateKeyXml);
            PlayerPrefs.Save();
        }
        done(work.Result.Proof);
    }

    /// <returns>The key to keep (a new one if none was stored or it was unreadable) and the proof.</returns>
    public static (string PrivateKeyXml, Proof Proof) Prove(string storedPrivateKeyXml, string worldIdentity, string challenge)
    {
        using RSA rsa = LoadOrCreate(storedPrivateKeyXml, out string privateKeyXml);
        byte[] signature = rsa.SignData(PlayerIdentityProof.BuildMessage(worldIdentity, challenge), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return (privateKeyXml, new Proof(PlayerIdentityProof.FormatPublicKey(rsa.ExportParameters(false)), Convert.ToBase64String(signature)));
    }

    private static RSA LoadOrCreate(string storedPrivateKeyXml, out string privateKeyXml)
    {
        if (!string.IsNullOrEmpty(storedPrivateKeyXml))
        {
            RSA stored = CreateRsa();
            try
            {
                stored.FromXmlString(storedPrivateKeyXml);
                if (stored.KeySize == PlayerIdentityProof.KEY_SIZE_BITS)
                {
                    privateKeyXml = storedPrivateKeyXml;
                    return stored;
                }
            }
            catch (Exception)
            {
                // Unreadable (the runtimes throw different exception types for bad text): made anew below
            }
            stored.Dispose();
        }

        RSA created = CreateRsa();
        privateKeyXml = created.ToXmlString(true);
        return created;
    }

    private static RSA CreateRsa()
    {
#if NET
        return RSA.Create(PlayerIdentityProof.KEY_SIZE_BITS);
#else
        // Mono's RSA.Create() has no size; this constructor makes the key on first use and keeps it in no key store
        return new RSACryptoServiceProvider(PlayerIdentityProof.KEY_SIZE_BITS);
#endif
    }

    // The identity is the server's text, so only a hash of it goes into the name
    private static string GetPrefName(string worldIdentity)
    {
        using SHA256 sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(worldIdentity ?? string.Empty));
        StringBuilder name = new(KEY_PREF_PREFIX);
        for (int i = 0; i < 12; i++)
        {
            name.Append(hash[i].ToString("X2"));
        }
        return name.ToString();
    }
}

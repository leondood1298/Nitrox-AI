using System;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.MultiplayerSession
{
    [Serializable]
    public class AuthenticationContext
    {
        public string Username { get; }
        public Optional<string> ServerPassword { get; }

        // See PlayerIdentityProof. The server ties the name to this key on the first join.
        public string PlayerPublicKey { get; }

        public string PlayerSignature { get; }

        public AuthenticationContext(string username, Optional<string> serverPassword, string playerPublicKey, string playerSignature)
        {
            Username = username;
            ServerPassword = serverPassword;
            PlayerPublicKey = playerPublicKey;
            PlayerSignature = playerSignature;
        }
    }
}

using Nitrox.Model.DataStructures;

namespace NitroxClient.Communication.MultiplayerSession;

public static class JoinPassword
{
    // A password typed for another server must never reach this one
    public static Optional<string> ToSend(bool serverRequiresPassword, Optional<string> typedForThisAttempt)
    {
        return serverRequiresPassword ? typedForThisAttempt : Optional.Empty;
    }
}

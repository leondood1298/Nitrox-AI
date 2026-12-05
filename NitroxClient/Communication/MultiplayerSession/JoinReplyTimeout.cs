using System;

namespace NitroxClient.Communication.MultiplayerSession;

/// <summary>
///     How long a joining client waits for the server's reply at each step; null where it waits on the player.
/// </summary>
public static class JoinReplyTimeout
{
    public static readonly TimeSpan POLICY_REPLY = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan RESERVATION_REPLY = TimeSpan.FromSeconds(20);

    public static TimeSpan? For(MultiplayerSessionConnectionStage stage) => stage switch
    {
        MultiplayerSessionConnectionStage.ESTABLISHING_SERVER_POLICY => POLICY_REPLY,
        MultiplayerSessionConnectionStage.AWAITING_SESSION_RESERVATION => RESERVATION_REPLY,
        _ => null
    };
}

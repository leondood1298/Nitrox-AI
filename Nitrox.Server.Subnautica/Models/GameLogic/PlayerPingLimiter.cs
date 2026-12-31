using System.Collections.Generic;
using Nitrox.Model.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Bounds how many pings a player can send; a modified client could otherwise fill everybody's screen.
/// </summary>
internal sealed class PlayerPingLimiter(TimeProvider timeProvider)
{
    // The game shows three of a player's pings at a time
    public const int BURST = 5;

    public static readonly TimeSpan WINDOW = TimeSpan.FromSeconds(5);

    private readonly TimeProvider timeProvider = timeProvider;
    private readonly Lock locker = new();
    private readonly Dictionary<SessionId, Queue<TimeSpan>> sent = [];

    public bool TryPing(SessionId sessionId)
    {
        lock (locker)
        {
            TimeSpan now = timeProvider.GetElapsedTime(0);
            if (!sent.TryGetValue(sessionId, out Queue<TimeSpan>? times))
            {
                times = new Queue<TimeSpan>();
                sent[sessionId] = times;
            }
            while (times.Count > 0 && now - times.Peek() >= WINDOW)
            {
                times.Dequeue();
            }
            if (times.Count >= BURST)
            {
                return false;
            }
            times.Enqueue(now);
            return true;
        }
    }
}

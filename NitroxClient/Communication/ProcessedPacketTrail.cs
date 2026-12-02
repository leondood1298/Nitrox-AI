using System.Collections.Generic;
using System.Linq;

namespace NitroxClient.Communication;

/// <summary>
///     Diagnostic [RPB1]: the last packets this game acted on, with the frame they were acted on in, so that something
///     destroyed at the end of a frame can be matched with what was received in it (see <c>RemoteBodyWatch</c>).
/// </summary>
public static class ProcessedPacketTrail
{
    public const int CAPACITY = 32;

    private static readonly Queue<(int Frame, string Packet)> trail = new();

    public static void Add(int frame, string packet)
    {
        lock (trail)
        {
            trail.Enqueue((frame, packet));
            while (trail.Count > CAPACITY)
            {
                trail.Dequeue();
            }
        }
    }

    /// <returns>The packets acted on from <paramref name="fromFrame" /> on, oldest first.</returns>
    public static List<string> Since(int fromFrame)
    {
        lock (trail)
        {
            return trail.Where(entry => entry.Frame >= fromFrame).Select(entry => $"#{entry.Frame} {entry.Packet}").ToList();
        }
    }
}

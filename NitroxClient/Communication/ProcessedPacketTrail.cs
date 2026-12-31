using System.Collections.Generic;
using System.Linq;

namespace NitroxClient.Communication;

/// <summary>
///     Diagnostic: the last packets we processed with their frame, to match something destroyed at the end of a frame with what arrived in it.
/// </summary>
public static class ProcessedPacketTrail
{
    private const int CAPACITY = 32;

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

    public static List<string> Since(int fromFrame)
    {
        lock (trail)
        {
            return trail.Where(entry => entry.Frame >= fromFrame).Select(entry => $"#{entry.Frame} {entry.Packet}").ToList();
        }
    }
}

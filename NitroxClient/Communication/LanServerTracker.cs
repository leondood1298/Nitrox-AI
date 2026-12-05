using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace NitroxClient.Communication;

/// <summary>
///     Which LAN servers still answer. One that has not answered for <see cref="EXPIRY" /> leaves the list.
/// </summary>
public sealed class LanServerTracker
{
    // Several missed broadcasts, so one lost packet does not make a server blink out
    public static readonly TimeSpan EXPIRY = TimeSpan.FromSeconds(10);

    private readonly Dictionary<IPEndPoint, DateTime> lastAnswerByServer = [];

    public IEnumerable<IPEndPoint> Known => lastAnswerByServer.Keys;

    /// <returns>True when this server was not known yet.</returns>
    public bool Answered(IPEndPoint server, DateTime now)
    {
        bool isNew = !lastAnswerByServer.ContainsKey(server);
        lastAnswerByServer[server] = now;
        return isNew;
    }

    public List<IPEndPoint> TakeSilent(DateTime now)
    {
        List<IPEndPoint> silent = lastAnswerByServer.Where(pair => now - pair.Value > EXPIRY).Select(pair => pair.Key).ToList();
        foreach (IPEndPoint server in silent)
        {
            lastAnswerByServer.Remove(server);
        }
        return silent;
    }

    // While the list was closed nobody asked, so every known server gets a fresh chance to answer
    public void RestartWaiting(DateTime now)
    {
        foreach (IPEndPoint server in lastAnswerByServer.Keys.ToList())
        {
            lastAnswerByServer[server] = now;
        }
    }

    public void Forget(IPEndPoint server) => lastAnswerByServer.Remove(server);

    public void Clear() => lastAnswerByServer.Clear();
}

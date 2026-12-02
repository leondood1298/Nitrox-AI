using System.Collections.Generic;
using NitroxClient.Communication;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
///     Diagnostic [RPB1]: tells when another player's body is destroyed while that player is still in the game, with what
///     held it and the packets acted on in the frames before. A player killed with a Bleeder on them lost their body in the
///     other games this way, by a cause not found in the code yet; the body is made again (RemotePlayer.EnsureBody).
/// </summary>
public sealed class RemoteBodyWatch : MonoBehaviour
{
    /// <summary>
    ///     A destroy takes effect at the end of the frame it was asked in, sometimes a frame later for a parent's children.
    /// </summary>
    private const int FRAMES_BACK = 2;

    private RemotePlayer remotePlayer;
    private bool quitting;

    public void Init(RemotePlayer player)
    {
        remotePlayer = player;
    }

    private void OnApplicationQuit()
    {
        quitting = true;
    }

    private void OnDestroy()
    {
        if (quitting || remotePlayer == null || remotePlayer.IsRemoved)
        {
            return;
        }
        List<string> path = [];
        for (Transform parent = transform.parent; parent; parent = parent.parent)
        {
            path.Add(parent.name);
        }
        string heldBy = path.Count > 0 ? string.Join(" < ", path) : "nothing (world root)";
        string packets = string.Join(", ", ProcessedPacketTrail.Since(Time.frameCount - FRAMES_BACK));
        string packetList = packets.Length > 0 ? packets : "none";
        Log.Warn($"[RPB1] {remotePlayer.PlayerName}'s body destroyed at {transform.position} in frame {Time.frameCount}; held by {heldBy}; packets acted on since frame {Time.frameCount - FRAMES_BACK}: {packetList}; stack: {System.Environment.StackTrace}");
    }
}

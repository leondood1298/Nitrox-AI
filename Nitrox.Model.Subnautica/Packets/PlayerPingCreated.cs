using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Carries what was marked rather than a sentence, so each player reads it in their own language
[Serializable]
public class PlayerPingCreated(SessionId sessionId, string targetTechType, string targetName, NitroxVector3 position, NitroxId pingId)
    : Packet
{
    // Set by the server
    public SessionId SessionId { get; } = sessionId;

    public string TargetTechType { get; } = targetTechType;

    // For a target without tech type (terrain, a wreck part)
    public string TargetName { get; } = targetName;

    public NitroxVector3 Position { get; } = position;
    public NitroxId PingId { get; } = pingId;
}

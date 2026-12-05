using System;
using System.Collections.Generic;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Goals that followed the Aurora's warnings and explosion, taken back when the Aurora was restored; only the client's story data names them
[Serializable]
public class AuroraFollowUpGoalsCleared : Packet
{
    public List<string> GoalKeys { get; }

    public AuroraFollowUpGoalsCleared(List<string> goalKeys)
    {
        GoalKeys = goalKeys;
    }
}

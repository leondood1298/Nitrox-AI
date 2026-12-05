using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// A creature decoy launched from a Cyclops, for the other clients to show a copy
[Serializable]
public sealed class CyclopsDecoyUpdate : Packet
{
    public enum Phase
    {
        LAUNCHED,

        SETTLED,

        ENDED
    }

    public NitroxId CyclopsId { get; }
    public NitroxId DecoyId { get; }
    public NitroxVector3 Position { get; }
    public Phase DecoyPhase { get; }

    public CyclopsDecoyUpdate(NitroxId cyclopsId, NitroxId decoyId, NitroxVector3 position, Phase decoyPhase)
    {
        CyclopsId = cyclopsId;
        DecoyId = decoyId;
        Position = position;
        DecoyPhase = decoyPhase;
    }

    public override string ToString()
    {
        return $"[{nameof(CyclopsDecoyUpdate)} CyclopsId: {CyclopsId}, DecoyId: {DecoyId}, Position: {Position}, Phase: {DecoyPhase}]";
    }
}

using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.Packets;

// The timer MedicalCabinet.Start set on load; the first one the server gets is kept, later clients get the stored one
[Serializable]
public class MedicalCabinetTimerStarted : Packet
{
    public NitroxId Id { get; }
    public MedicalCabinetMetadata State { get; }

    public MedicalCabinetTimerStarted(NitroxId id, MedicalCabinetMetadata state)
    {
        Id = id;
        State = state;
    }
}

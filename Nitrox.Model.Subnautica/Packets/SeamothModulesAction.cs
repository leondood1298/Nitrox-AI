using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class SeamothModulesAction : Packet
{
    public NitroxTechType TechType { get; }
    public int SlotID { get; }
    public NitroxId Id { get; }

    // Vehicle.quickSlotCharge; sets the perimeter defense's radius and damage
    public float Charge { get; }

    // Vehicle.GetSlotCharge; picks the effect
    public float ChargeScalar { get; }

    public SeamothModulesAction(NitroxTechType techType, int slotID, NitroxId id, float charge, float chargeScalar)
    {
        TechType = techType;
        SlotID = slotID;
        Id = id;
        Charge = charge;
        ChargeScalar = chargeScalar;
    }
}

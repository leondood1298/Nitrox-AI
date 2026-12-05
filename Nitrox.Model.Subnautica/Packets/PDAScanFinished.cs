using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica.Packets;

// A client reports one more scan; the server sends everyone the progress it counted
[Serializable]
public class PDAScanFinished : Packet
{
    public NitroxId? Id { get; }
    public NitroxTechType TechType { get; }

    public int UnlockedAmount { get; }

    // From the client, as the server does not have PDAScanner's data
    public int TotalFragments { get; }

    public bool FullyResearched { get; }

    public bool Destroy { get; }
    public bool WasAlreadyResearched { get; }

    public PDAScanFinished(NitroxId? id, NitroxTechType techType, int unlockedAmount, int totalFragments, bool fullyResearched, bool destroy, bool wasAlreadyResearched = false)
    {
        Id = id;
        TechType = techType;
        UnlockedAmount = unlockedAmount;
        TotalFragments = totalFragments;
        FullyResearched = fullyResearched;
        Destroy = destroy;
        WasAlreadyResearched = wasAlreadyResearched;
    }
}

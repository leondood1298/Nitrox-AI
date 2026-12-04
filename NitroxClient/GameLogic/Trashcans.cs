using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A trash can destroys its items on every client that has it loaded. The client whose player put the item in tells
///     the server, as does the one simulating the trash can or its base, which may be nobody.
/// </summary>
public class Trashcans
{
    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;

    private readonly HashSet<NitroxId> putInByThisPlayer = [];

    public Trashcans(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
    }

    public void ItemPutIn(NitroxId itemId)
    {
        putInByThisPlayer.Add(itemId);
    }

    public void Destroyed(Trashcan trashcan, GameObject item)
    {
        if (!item.TryGetNitroxId(out NitroxId itemId))
        {
            return;
        }
        if (ShouldReport(putInByThisPlayer.Remove(itemId), SimulatesTrashcan(trashcan)))
        {
            packetSender.Send(new EntityDestroyed(itemId));
        }
    }

    internal static bool ShouldReport(bool putInByThisPlayer, bool simulatesTrashcan) => putInByThisPlayer || simulatesTrashcan;

    // Under a SubRoot the SubRoot's simulation counts
    private bool SimulatesTrashcan(Trashcan trashcan)
    {
        if (trashcan.transform.parent && trashcan.transform.parent.GetComponent<SubRoot>())
        {
            return trashcan.transform.parent.TryGetNitroxId(out NitroxId subRootId) && simulationOwnership.HasAnyLockType(subRootId);
        }
        return trashcan.TryGetNitroxId(out NitroxId trashcanId) && simulationOwnership.HasAnyLockType(trashcanId);
    }
}

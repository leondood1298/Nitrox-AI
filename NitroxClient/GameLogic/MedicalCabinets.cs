using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     The server keeps a medical cabinet's state: the game would otherwise restart the next medkit's timer whenever the cabinet loads.
/// </summary>
public class MedicalCabinets
{
    private readonly Entities entities;
    private readonly EntityMetadataManager entityMetadataManager;
    private readonly IPacketSender packetSender;
    private readonly ItemSources itemSources;

    private readonly HashSet<MedicalCabinet> timersReported = [];

    public MedicalCabinets(Entities entities, EntityMetadataManager entityMetadataManager, IPacketSender packetSender, ItemSources itemSources)
    {
        this.entities = entities;
        this.entityMetadataManager = entityMetadataManager;
        this.packetSender = packetSender;
        this.itemSources = itemSources;
    }

    public void Updated(MedicalCabinet cabinet, bool hadMedKit)
    {
        // While joining, a cabinet still runs on the timer the game started when loading it, not on the stored one.
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            return;
        }
        ReportTimerOnce(cabinet);
        if (!hadMedKit && cabinet.hasMedKit)
        {
            BroadcastState(cabinet);
        }
    }

    // Until a cabinet is clicked or its medkit appears, each client runs its own timer; the server keeps the first one reported.
    private void ReportTimerOnce(MedicalCabinet cabinet)
    {
        if (timersReported.Contains(cabinet) || !cabinet.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        // MedicalCabinet.Start has not run yet when there is no state
        if (entityMetadataManager.TryExtract(cabinet, out EntityMetadata metadata) && metadata is MedicalCabinetMetadata state)
        {
            timersReported.Add(cabinet);
            packetSender.Send(new MedicalCabinetTimerStarted(id, state));
        }
    }

    // Two players can take the medkit at the same moment; the server gives it to one (see ItemSources).
    public void Clicking(MedicalCabinet cabinet)
    {
        if (cabinet.doorOpen && cabinet.hasMedKit && cabinet.TryGetNitroxId(out NitroxId id))
        {
            itemSources.Expect(TechType.FirstAidKit, id, "medkit");
        }
    }

    // Every client makes the medkit at the same game time, so their copies of the state are the same.
    public void BroadcastState(MedicalCabinet cabinet)
    {
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            return;
        }
        if (cabinet.TryGetIdOrWarn(out NitroxId id) && entityMetadataManager.TryExtract(cabinet, out EntityMetadata metadata))
        {
            entities.BroadcastMetadataUpdate(id, metadata);
        }
    }
}

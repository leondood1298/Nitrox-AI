using NitroxClient.GameLogic.InitialSync.Abstract;

namespace NitroxClient.GameLogic.InitialSync;

// Runs before any teleporter spawns: a teleporter reads the active ones once, when it starts
public sealed class PrecursorTeleporterInitialSyncProcessor : InitialSyncProcessor
{
    public PrecursorTeleporterInitialSyncProcessor(PrecursorTeleporters precursorTeleporters)
    {
        AddStep(sync => precursorTeleporters.SetActive(sync.ActiveTeleporters));
    }
}

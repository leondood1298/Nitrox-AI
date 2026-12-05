using NitroxClient.GameLogic.InitialSync.Abstract;

namespace NitroxClient.GameLogic.InitialSync;

public sealed class TimeCapsuleInitialSyncProcessor : InitialSyncProcessor
{
    public TimeCapsuleInitialSyncProcessor(TimeCapsules timeCapsules)
    {
        AddDependency<PdaInitialSyncProcessor>();
        AddStep(sync => timeCapsules.RestoreCollected(sync.CollectedTimeCapsules));
    }
}

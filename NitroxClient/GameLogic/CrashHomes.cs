using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     Pairs each crash home with its crashfish, which is loaded separately: a home whose fish is not here yet waits for it
///     instead of making another one.
/// </summary>
public sealed class CrashHomes
{
    private readonly Dictionary<NitroxId, NitroxId> crashIdByHomeId = [];

    public void Apply(CrashHome home, NitroxId homeId, Optional<NitroxId> crashId)
    {
        if (!crashId.HasValue)
        {
            crashIdByHomeId.Remove(homeId);
            return;
        }
        crashIdByHomeId[homeId] = crashId.Value;
        TryPair(home);
    }

    public void TryPair(CrashHome home)
    {
        if (home.crash || !home.TryGetNitroxId(out NitroxId homeId) || !crashIdByHomeId.TryGetValue(homeId, out NitroxId crashId))
        {
            return;
        }
        if (NitroxEntity.TryGetComponentFrom(crashId, out Crash crash))
        {
            home.crash = crash;
        }
    }

    public void Forget(NitroxId homeId) => crashIdByHomeId.Remove(homeId);
}

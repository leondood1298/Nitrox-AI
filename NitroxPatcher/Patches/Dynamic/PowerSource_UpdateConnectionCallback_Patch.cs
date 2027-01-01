using System.Collections.Generic;
using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Bases;
using NitroxClient.GameLogic.Spawning.Metadata;
using Mathf = UnityEngine.Mathf;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts a source whose power visibly changed, or whose fuel was used up further, from the player simulating its owner. The game calls this method
/// once a second: in between, a source in use may be emptied and refilled with every frame, which the others would take for a power outage.
/// </summary>
public sealed partial class PowerSource_UpdateConnectionCallback_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.UpdateConnectionCallback());

    private static readonly Dictionary<NitroxId, (float Power, float ToConsume)> lastBroadcasts = [];

    public static void Postfix(PowerSource __instance)
    {
        // While bases are rebuilt, a source runs for a moment before it gets its stored power back
        if (!__instance.TryGetNitroxId(out NitroxId id) || BuildingHandler.IsResyncing)
        {
            return;
        }

        if (__instance.IsPowerSimulatedElsewhere())
        {
            lastBroadcasts.Remove(id);
            return;
        }

        // Extracted from the object because the component with the extractor differs per source
        Optional<EntityMetadata> metadata = Resolve<EntityMetadataManager>().Extract(__instance.gameObject);
        if (!metadata.HasValue)
        {
            return;
        }

        float power = __instance.power;
        // A reactor in use may stay full while its fuel is used up. 10 is what a bioreactor makes in 12 seconds
        float toConsume = metadata.Value is BaseReactorMetadata reactorMetadata ? reactorMetadata.ToConsume : 0f;
        // Power is mostly shown rounded, and a base is lit by anything above zero
        if (lastBroadcasts.TryGetValue(id, out (float Power, float ToConsume) last) && Mathf.RoundToInt(last.Power) == Mathf.RoundToInt(power) &&
            last.Power > 0f == power > 0f && Mathf.Abs(last.ToConsume - toConsume) < 10f)
        {
            return;
        }

        Resolve<Entities>().BroadcastMetadataUpdate(id, metadata.Value);
        lastBroadcasts[id] = (power, toConsume);
    }
}

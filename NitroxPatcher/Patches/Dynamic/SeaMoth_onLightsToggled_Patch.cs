using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class SeaMoth_onLightsToggled_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeaMoth t) => t.onLightsToggled(default(bool)));

    public static void Postfix(SeaMoth __instance)
    {
        // A SeaMoth that is being spawned gets its id only after its lights follow its power for the first time
        // (VehicleEntitySpawner sets it a few frames after enabling it). That toggle is the game's own, the saved
        // state comes with the metadata, so nothing is to be sent for it.
        if (__instance.TryGetNitroxId(out NitroxId id))
        {
            SeamothMetadata metadata = Resolve<SeamothMetadataExtractor>().Extract(__instance);
            Resolve<Entities>().BroadcastMetadataUpdate(id, metadata);
        }
    }
}

using System.Collections;
using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// Otherwise every client would spawn its own babies every session; they are spawned once, as entities
public sealed partial class SeaEmperorBabiesSpawner_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeaEmperorBabiesSpawner t) => t.Start());

    public static bool Prefix(SeaEmperorBabiesSpawner __instance, ref IEnumerator __result)
    {
        __result = Resolve<SeaEmperorBabies>().Spawn(__instance);
        return false;
    }
}

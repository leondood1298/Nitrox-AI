using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class PrecursorActivatedPillar_OnTriggerExit_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PrecursorActivatedPillar t) => t.OnTriggerExit(default));

    public static bool Prefix(PrecursorActivatedPillar __instance, Collider col)
    {
        return Resolve<PrecursorProximityTriggers>().PillarExited(__instance, col);
    }
}

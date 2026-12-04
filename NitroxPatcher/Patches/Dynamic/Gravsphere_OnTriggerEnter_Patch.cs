using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Gravsphere_OnTriggerEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Gravsphere t) => t.OnTriggerEnter(default(Collider)));

    public static bool Prefix(Gravsphere __instance, Collider collider)
    {
        return Resolve<GravityTraps>().MayAttract(__instance, collider);
    }
}

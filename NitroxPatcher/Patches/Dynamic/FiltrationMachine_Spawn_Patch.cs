using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A filtration machine's water and salt are made by the client simulating it and reported as its items.
/// </summary>
public sealed partial class FiltrationMachine_Spawn_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FiltrationMachine t) => t.Spawn(default));

    public static bool Prefix(FiltrationMachine __instance, GameObject prefab, ref bool __result)
    {
        return Resolve<FiltrationMachines>().LetGameSpawn(__instance, prefab, ref __result);
    }
}

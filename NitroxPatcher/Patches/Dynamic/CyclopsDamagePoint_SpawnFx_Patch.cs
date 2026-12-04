using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Gives a damage point the leak effect every client picks for it (see <see cref="Cyclops.GetDamagePointEffect" />)
///     instead of the one CyclopsExternalDamageManager.CreatePoint picked at random.
/// </summary>
public sealed partial class CyclopsDamagePoint_SpawnFx_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CyclopsDamagePoint t) => t.SpawnFx(default));

    public static void Prefix(CyclopsDamagePoint __instance, ref GameObject prefabGo)
    {
        // The manager is set in its Start; a point spawned from its entity before that brings its effect already
        if (!__instance.manager)
        {
            return;
        }
        GameObject effect = Cyclops.GetDamagePointEffect(__instance.manager, __instance);
        if (effect)
        {
            prefabGo = effect;
        }
    }
}

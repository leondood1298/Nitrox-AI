using System.Reflection;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Warper looks at the player it inspects (<see cref="WarperInspectPlayer_Evaluate_Patch" />).
/// </summary>
public sealed partial class WarperInspectPlayer_StartPerform_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarperInspectPlayer t) => t.StartPerform(default, default));

    public static bool Prefix(WarperInspectPlayer __instance)
    {
        GameObject? player = WarperInspectPlayer_Evaluate_Patch.InspectedPlayer(__instance);
        if (player)
        {
            __instance.swimBehaviour.LookAt(player.transform);
        }
        return false;
    }
}

using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the client simulating an infected creature may cure it, so a cure ball's touch counts there and the ball is
///     then removed for everybody.
/// </summary>
public sealed partial class EnzymeBall_OnTriggerEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((EnzymeBall t) => t.OnTriggerEnter(default));

    public static bool Prefix(Collider col, out bool __state)
    {
        return Resolve<EnzymeBalls>().MayCure(col, out __state);
    }

    public static void Postfix(EnzymeBall __instance, bool __state)
    {
        Resolve<EnzymeBalls>().OnTouched(__instance, __state);
    }
}

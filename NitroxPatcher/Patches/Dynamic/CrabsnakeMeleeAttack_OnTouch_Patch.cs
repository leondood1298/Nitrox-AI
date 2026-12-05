using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class CrabsnakeMeleeAttack_OnTouch_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CrabsnakeMeleeAttack t) => t.OnTouch(default(Collider)));

    public static bool Prefix(CrabsnakeMeleeAttack __instance) => Resolve<CreatureBites>().MayBite(__instance);
}

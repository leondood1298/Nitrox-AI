using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// Only the client simulating the Reaper bites, grabs or starts the death cinematic
public sealed partial class ReaperMeleeAttack_OnTouch_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ReaperMeleeAttack t) => t.OnTouch(default(Collider)));

    public static bool Prefix(ReaperMeleeAttack __instance) => Resolve<CreatureBites>().MayBite(__instance);
}

using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// The ball of a Warper another client simulates warps only the local player
public sealed partial class WarpBall_Warp_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarpBall t) => t.Warp(default(GameObject), default(Vector3)));

    public static bool Prefix(WarpBall __instance, GameObject target) => Resolve<SharedCreatureSpawns>().MayWarp(__instance, target);
}

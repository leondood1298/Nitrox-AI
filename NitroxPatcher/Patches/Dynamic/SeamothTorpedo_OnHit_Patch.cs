using System.Reflection;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game explodes a torpedo that struck something twice (OnHit, then OnEnergyDepleted), so it is broadcast as
///     collided and the other clients explode their copy twice as well.
/// </summary>
public sealed partial class SeamothTorpedo_OnHit_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeamothTorpedo t) => t.OnHit(default(RaycastHit)));

    public static void Prefix(SeamothTorpedo __instance)
    {
        SeamothTorpedo_Explode_Patch.BroadcastExplosion(__instance, true);
    }
}

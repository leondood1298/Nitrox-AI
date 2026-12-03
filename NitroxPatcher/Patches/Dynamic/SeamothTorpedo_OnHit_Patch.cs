using System.Reflection;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A torpedo of this game struck something: the game explodes it twice (Bullet.Update calls OnHit, then OnEnergyDepleted once
///     Deactivate has emptied its energy), so its explosion is broadcast as one that the other games repeat as well. With one
///     explosion there and two here, a gas torpedo's damage depended on which game simulated the creature it hit.
/// </summary>
public sealed partial class SeamothTorpedo_OnHit_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeamothTorpedo t) => t.OnHit(default(RaycastHit)));

    public static void Prefix(SeamothTorpedo __instance)
    {
        SeamothTorpedo_Explode_Patch.BroadcastExplosion(__instance, true);
    }
}

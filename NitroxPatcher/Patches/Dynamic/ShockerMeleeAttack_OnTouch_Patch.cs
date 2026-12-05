using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     An Ampeel's shock skips MeleeAttack.CanBite; the simulating client decides it like any bite, on remote players too.
///     It calls LiveMixin.TakeDamage without a dealer, so it is marked as our attack for <see cref="CreatureHealthManager" />.
/// </summary>
public sealed partial class ShockerMeleeAttack_OnTouch_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ShockerMeleeAttack t) => t.OnTouch(default(Collider)));

    public static bool Prefix(ShockerMeleeAttack __instance, Collider collider, out (float TimeLastShock, bool LocalAttack) __state)
    {
        __state = (__instance.timeLastElectricalDamage, false);
        if (!Resolve<CreatureBites>().MayBite(__instance) || Resolve<CreatureAttacksOnPlayers>().TryShockRemotePlayer(__instance, collider))
        {
            return false;
        }

        // A shocker nobody simulates shocks on every client, each keeping its own hits
        Creature creature = __instance.creature;
        if (creature && creature.TryGetNitroxId(out NitroxId creatureId) && Resolve<SimulationOwnership>().HasAnyLockType(creatureId))
        {
            __state.LocalAttack = true;
            Resolve<CreatureHealthManager>().LocalAttackCount++;
        }
        return true;
    }

    public static void Postfix(ShockerMeleeAttack __instance, bool __runOriginal, (float TimeLastShock, bool LocalAttack) __state)
    {
        // The shock landed: the other clients show it
        if (__runOriginal && __instance.timeLastElectricalDamage != __state.TimeLastShock)
        {
            Resolve<CreatureBites>().Bit(__instance);
        }
    }

    public static void Finalizer((float TimeLastShock, bool LocalAttack) __state)
    {
        if (__state.LocalAttack)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount--;
        }
    }
}

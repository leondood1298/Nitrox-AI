using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     An Ampeel's shock does not go through MeleeAttack.CanBite. Its simulating player's game decides it like any bite,
///     on another player's body too (<see cref="CreatureAttacksOnPlayers.TryShockRemotePlayer" />); a copy on another game
///     only shows the shocks it is sent (<see cref="CreatureBites" />). The shock names no dealer to LiveMixin.TakeDamage, so in
///     the simulating player's game it is marked as an attack of this game: <see cref="CreatureHealthManager" /> then sends a shock
///     on a vehicle, Cyclops or creature another game simulates to that game.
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

        // A shocker nobody simulates shocks in every game: each keeps its own hits as before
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
        // The shock landed on this game: the others show it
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

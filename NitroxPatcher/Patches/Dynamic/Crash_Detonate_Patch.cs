using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the simulating game's Crashfish explodes as the game does; the others show it when told
///     (<see cref="CreatureEffects" />, <see cref="CrashExplosion" />). Its DamageSystem.RadiusDamage names no dealer, so in the
///     simulating game it is marked as an attack of this game: <see cref="CreatureHealthManager" /> then sends its hit on a vehicle,
///     Cyclops or creature another game simulates to that game. Players are not concerned: each is hurt by their own game's explosion.
/// </summary>
public sealed partial class Crash_Detonate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Crash t) => t.Detonate());

    public static bool Prefix(Crash __instance, out bool __state)
    {
        bool detonates = Resolve<CreatureEffects>().MayDetonate(__instance);
        __state = CrashExplosion.IsAttackOfThisGame(detonates, __instance.TryGetNitroxId(out _));
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount++;
        }
        return detonates;
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount--;
        }
    }
}

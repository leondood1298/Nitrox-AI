using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the simulating client's Crashfish explodes; the others show it when told. Its DamageSystem.RadiusDamage names no
///     dealer, so it is marked as a local attack: its hits on what other clients simulate, or on remote players, are sent to them.
/// </summary>
public sealed partial class Crash_Detonate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Crash t) => t.Detonate());

    public static bool Prefix(Crash __instance, out bool __state)
    {
        bool detonates = Resolve<CreatureEffects>().MayDetonate(__instance);
        // A fish without an id explodes on every client and keeps its hits local
        __state = detonates && __instance.TryGetNitroxId(out _);
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount++;
            Resolve<CreatureAttacksOnPlayers>().BeginExplosion(__instance.gameObject);
        }
        return detonates;
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount--;
            Resolve<CreatureAttacksOnPlayers>().EndExplosion();
        }
    }
}

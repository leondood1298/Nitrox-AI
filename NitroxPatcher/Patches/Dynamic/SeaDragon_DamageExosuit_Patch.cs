using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Sea Dragon's hold hurts the Prawn Suit without naming a dealer to LiveMixin.TakeDamage, and only in the game that simulates
///     the Sea Dragon (the others cancel it, see SeaDragonGrabExosuitProcessor): marks it as an attack of this game so that
///     <see cref="CreatureHealthManager" /> sends it to the Prawn Suit's simulating player.
/// </summary>
public sealed partial class SeaDragon_DamageExosuit_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeaDragon t) => t.DamageExosuit());

    public static void Prefix(SeaDragon __instance, out bool __state)
    {
        __state = __instance.TryGetNitroxId(out NitroxId seaDragonId) && Resolve<SimulationOwnership>().HasAnyLockType(seaDragonId);
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount++;
        }
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount--;
        }
    }
}

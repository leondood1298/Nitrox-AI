using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Sea Dragon's hold calls LiveMixin.TakeDamage without a dealer, only on the client simulating the Sea Dragon. Marks it
///     as our attack so <see cref="CreatureHealthManager" /> sends it to the client simulating the Prawn Suit.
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

using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the base's holder runs crush depth damage. The damage it does to a cell is told to everyone like any other
///     hit on a cell (see <see cref="BaseHullDamages" /> and LiveMixin_TakeDamage_Patch).
/// </summary>
public sealed partial class BaseHullStrength_CrushDamageUpdate_Patch : NitroxPatch, IDynamicPatch
{
    internal static readonly MethodInfo TARGET_METHOD = Reflect.Method((BaseHullStrength t) => t.CrushDamageUpdate());

    public static bool Prefix(BaseHullStrength __instance)
    {
        return __instance.TryGetNitroxId(out NitroxId baseId) && Resolve<SimulationOwnership>().HasAnyLockType(baseId);
    }
}

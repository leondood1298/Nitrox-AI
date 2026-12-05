using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game starts an action out of turn when a creature is scared, hit or lands, past the gate of Creature.UpdateBehaviour
///     (see <see cref="AI.MayChooseAction" />).
/// </summary>
public sealed partial class Creature_TryStartAction_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Creature t) => t.TryStartAction(default));

    public static bool Prefix(Creature __instance, ref bool __result)
    {
        if (Resolve<AI>().MayChooseAction(__instance))
        {
            return true;
        }
        __result = false;
        return false;
    }
}

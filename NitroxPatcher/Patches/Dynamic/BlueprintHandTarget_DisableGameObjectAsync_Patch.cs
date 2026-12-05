using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A blueprint viewed in the hand before it is learned gives the reward of a known blueprint at the end of the view,
///     once, to whoever used it first (see <see cref="ItemSources.ExpectReward" />).
/// </summary>
public sealed partial class BlueprintHandTarget_DisableGameObjectAsync_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((BlueprintHandTarget t) => t.DisableGameObjectAsync()));

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        // The state machine copies the box (its "this") into local 1 at the start of every step
        return BlueprintHandTarget_UnlockBlueprint_Patch.ReplaceReward(instructions, new CodeInstruction(OpCodes.Ldloc_1));
    }
}

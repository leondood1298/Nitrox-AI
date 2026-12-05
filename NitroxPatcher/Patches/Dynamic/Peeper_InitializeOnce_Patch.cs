using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game's born-hero roll (Random.value) is fixed per peeper and only made by its simulating client.
/// </summary>
public sealed partial class Peeper_InitializeOnce_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Peeper t) => t.InitializeOnce());

    /*
     * if (!string.Equals("safeShallows", ...) && Peeper_InitializeOnce_Patch.GetBornHeroRoll(this) < 0.05f)    <--- was Random.value
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward(new CodeMatch(OpCodes.Call, AccessTools.PropertyGetter(typeof(UnityEngine.Random), nameof(UnityEngine.Random.value))))
                                            .ThrowIfInvalid("Could not find the born hero roll")
                                            .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                                            .Insert(new CodeInstruction(OpCodes.Call, Reflect.Method(() => GetBornHeroRoll(default))))
                                            .InstructionEnumeration();
    }

    public static float GetBornHeroRoll(Peeper peeper)
    {
        return Resolve<CreatureInfections>().GetBornHeroRoll(peeper);
    }
}

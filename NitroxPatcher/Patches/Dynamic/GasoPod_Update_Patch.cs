using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class GasoPod_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((GasoPod t) => t.Update());

    public static bool Prefix(GasoPod __instance) => Resolve<CreatureEffects>().MayReleaseGas(__instance);

    /*
     * if (this.timeLastGasPodDrop + this.minTimeBetweenPayloads <= Time.time && this.Scared.Value >= this.scaredTriggerValue && main && main.CanBeAttacked())
     * =>  ... && GasoPod_Update_Patch.CanAnyPlayerBeAttacked(main))
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward(new CodeMatch(OpCodes.Callvirt, Reflect.Method((Player t) => t.CanBeAttacked())))
                                            .ThrowIfInvalid($"Could not find {nameof(Player.CanBeAttacked)} in {nameof(GasoPod)}.{nameof(GasoPod.Update)}")
                                            .Set(OpCodes.Call, Reflect.Method(() => CanAnyPlayerBeAttacked(default)))
                                            .InstructionEnumeration();
    }

    // The player simulating the Gasopod may be indoors while another one frightens it
    public static bool CanAnyPlayerBeAttacked(Player localPlayer) => CreaturePlayers.Attackable(Resolve<PlayerManager>()).Count > 0;
}

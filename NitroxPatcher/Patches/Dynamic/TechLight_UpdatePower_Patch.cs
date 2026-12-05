using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the client simulating a floodlight draws base power for it; every client still switches the light with the base's power.
/// </summary>
public sealed partial class TechLight_UpdatePower_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((TechLight t) => t.UpdatePower());

    /*
     * PowerSystem.ConsumeEnergy(this.powerRelay, TechLight.powerPerSecond * TechLight.updateInterval, out float _);
     * becomes
     * TechLight_UpdatePower_Patch.ConsumeEnergy(this.powerRelay, TechLight.powerPerSecond * TechLight.updateInterval, out float _, this);
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward(new CodeMatch(OpCodes.Call, Reflect.Method(() => PowerSystem.ConsumeEnergy(default, default, out Reflect.Ref<float>.Field))))
                                            .ThrowIfInvalid($"Could not find the power draw in {nameof(TechLight)}.{nameof(TechLight.UpdatePower)}")
                                            .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0))
                                            .SetOperandAndAdvance(Reflect.Method(() => ConsumeEnergy(default, default, out Reflect.Ref<float>.Field, default)))
                                            .InstructionEnumeration();
    }

    public static bool ConsumeEnergy(IPowerInterface powerInterface, float amount, out float amountConsumed, TechLight techLight)
    {
        return Resolve<BasePowerConsumptionForwarder>().ConsumeEnergy(techLight.constructable, powerInterface, amount, out amountConsumed);
    }
}

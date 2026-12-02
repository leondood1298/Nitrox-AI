using System.Reflection;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     <see cref="ExosuitDrillArm.OnHit" /> plays the rock-hit sound and the sparks for the pilot only. Tells the others
///     when the drill starts or stops biting into something (the rock-hit loop starts or stops), so they see and hear it
///     too. Kept apart from <see cref="ExosuitDrillArm_OnHit_Patch" />, which is about the damage the drill deals.
/// </summary>
public sealed partial class ExosuitDrillArm_OnHitEffects_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ExosuitDrillArm t) => t.OnHit());

    public static void Prefix(ExosuitDrillArm __instance, out bool __state)
    {
        __state = __instance.loopHit && __instance.loopHit.playing;
    }

    public static void Postfix(ExosuitDrillArm __instance, bool __state)
    {
        bool hitting = __instance.loopHit && __instance.loopHit.playing;
        if (hitting == __state || !__instance.exosuit || !__instance.exosuit.GetPilotingMode())
        {
            return;
        }
        ExosuitArmAction action = hitting ? ExosuitArmAction.DRILL_HIT_START : ExosuitArmAction.DRILL_HIT_END;
        Resolve<ExosuitModuleEvent>().BroadcastArmAction(TechType.ExosuitDrillArmModule, __instance.exosuit, __instance, action);
    }
}

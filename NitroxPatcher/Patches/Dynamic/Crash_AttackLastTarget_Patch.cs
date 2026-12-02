using System.Reflection;
using NitroxClient.GameLogic;
using static Nitrox.Model.Subnautica.Packets.CreatureEffectPlayed;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Crashfish darting out to attack is shown on the other games' copies (<see cref="CreatureEffects" />).
/// </summary>
public sealed partial class Crash_AttackLastTarget_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Crash t) => t.AttackLastTarget());

    public static void Prefix(Crash __instance, out Crash.State __state)
    {
        __state = __instance.state;
    }

    public static void Postfix(Crash __instance, Crash.State __state)
    {
        Resolve<CreatureEffects>().CrashStateChanged(__instance, __instance.state != __state, CreatureEffect.CRASH_ATTACKING);
    }
}

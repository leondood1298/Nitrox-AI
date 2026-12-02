using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the simulating game's Crashfish explodes as the game does; the others show it when told
///     (<see cref="CreatureEffects" />, <see cref="CrashExplosion" />).
/// </summary>
public sealed partial class Crash_Detonate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Crash t) => t.Detonate());

    public static bool Prefix(Crash __instance) => Resolve<CreatureEffects>().MayDetonate(__instance);
}

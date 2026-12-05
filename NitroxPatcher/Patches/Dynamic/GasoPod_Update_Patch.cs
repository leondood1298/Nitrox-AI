using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class GasoPod_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((GasoPod t) => t.Update());

    public static bool Prefix(GasoPod __instance) => Resolve<CreatureEffects>().MayReleaseGas(__instance);
}

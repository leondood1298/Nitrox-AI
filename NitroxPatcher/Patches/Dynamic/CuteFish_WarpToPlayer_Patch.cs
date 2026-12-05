using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class CuteFish_WarpToPlayer_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CuteFish t) => t.WarpToPlayer());

    public static bool Prefix(CuteFish __instance) => Resolve<CuteFishes>().MayWarpToLocalPlayer(__instance);
}

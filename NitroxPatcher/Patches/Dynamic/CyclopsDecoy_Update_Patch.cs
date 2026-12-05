using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class CyclopsDecoy_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CyclopsDecoy t) => t.Update());

    public static void Postfix(CyclopsDecoy __instance)
    {
        Resolve<CyclopsDecoys>().OnUpdated(__instance);
    }
}

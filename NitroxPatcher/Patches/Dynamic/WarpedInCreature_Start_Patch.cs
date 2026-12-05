using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class WarpedInCreature_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarpedInCreature t) => t.Start());

    public static void Postfix(WarpedInCreature __instance) => Resolve<SharedCreatureSpawns>().Announce(__instance.gameObject);
}

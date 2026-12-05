using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class GhostLeviatanVoid_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((GhostLeviatanVoid t) => t.Start());

    public static void Postfix(GhostLeviatanVoid __instance) => Resolve<SharedCreatureSpawns>().AnnounceVoidGhost(__instance);
}

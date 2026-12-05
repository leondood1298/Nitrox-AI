using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class GhostLeviatanVoid_UpdateVoidBehaviour_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((GhostLeviatanVoid t) => t.UpdateVoidBehaviour());

    public static bool Prefix(GhostLeviatanVoid __instance) => Resolve<SharedCreatureSpawns>().MayUpdateVoidGhost(__instance);
}

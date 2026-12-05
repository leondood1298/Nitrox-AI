using System.Reflection;
using HarmonyLib;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A cure ball is sent as soon as it is made, as a player may click it while it still rides on the baby.
/// </summary>
public sealed partial class DropEnzymes_SpawnCureBallAsync_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((DropEnzymes t) => t.SpawnCureBallAsync()));

    public static void Postfix(object __instance, bool __result)
    {
        // The coroutine ends once the ball sits on the baby
        if (!__result)
        {
            Resolve<EnzymeBalls>().Spawned(Traverse.Create(__instance).Field("<>4__this").GetValue<DropEnzymes>());
        }
    }
}

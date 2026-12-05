using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// The game answers the time capsule check from its single time capsule; with several rockets each answers from its own
public sealed partial class RocketPreflightCheckManager_GetPreflightComplete_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((RocketPreflightCheckManager t) => t.GetPreflightComplete(default));

    public static bool Prefix(RocketPreflightCheckManager __instance, PreflightCheck preflightCheck, ref bool __result)
    {
        return preflightCheck != PreflightCheck.TimeCapsule || !Resolve<TimeCapsules>().TryGetPutAwayPreflight(__instance, out __result);
    }
}

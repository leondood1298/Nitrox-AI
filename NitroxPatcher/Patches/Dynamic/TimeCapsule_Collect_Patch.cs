using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// Gives the other players the encyclopedia entry of a time capsule we collect
public sealed partial class TimeCapsule_Collect_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((TimeCapsule t) => t.Collect());

    public static void Prefix(TimeCapsule __instance)
    {
        Resolve<TimeCapsules>().BroadcastCollected(__instance);
    }
}

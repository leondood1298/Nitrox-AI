using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// Disables the Sunbeam gun on every client, not only on the one at the terminal
public sealed partial class StoryGoalCustomEventHandler_NotifyGoalComplete_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((StoryGoalCustomEventHandler t) => t.NotifyGoalComplete(default));

    public static void Postfix(StoryGoalCustomEventHandler __instance, string key) => StoryManager.OnCustomEventGoalCompleted(__instance, key);
}

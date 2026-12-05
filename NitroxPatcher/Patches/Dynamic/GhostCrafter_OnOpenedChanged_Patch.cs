using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Opening a fabricator's menu asks for its lock, so that the picked craft starts at once; closing it without a craft gives it back.
/// </summary>
public sealed partial class GhostCrafter_OnOpenedChanged_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((GhostCrafter t) => t.OnOpenedChanged(default(bool)));

    public static void Postfix(GhostCrafter __instance, bool opened)
    {
        Resolve<Fabricators>().MenuOpenedChanged(__instance, opened);
    }
}

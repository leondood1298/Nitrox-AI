using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game destroys a home's crashfish with the home. Here the crashfish is a stored entity of its cell, paired with
///     its home again when both are loaded (see <see cref="CrashHomes" />).
/// </summary>
public sealed partial class CrashHome_OnDestroy_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CrashHome t) => t.OnDestroy());

    public static bool Prefix(CrashHome __instance)
    {
        if (__instance.TryGetNitroxId(out NitroxId crashHomeId))
        {
            Resolve<CrashHomes>().Forget(crashHomeId);
        }
        return false;
    }
}

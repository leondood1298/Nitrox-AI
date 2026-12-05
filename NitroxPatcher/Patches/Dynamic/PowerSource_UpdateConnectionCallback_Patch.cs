using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Lifepod cell has no update of its own, so its simulating client sends its level from this once-a-second check.
/// </summary>
public sealed partial class PowerSource_UpdateConnectionCallback_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.UpdateConnectionCallback());

    public static void Postfix(PowerSource __instance) => Resolve<BasePowerSources>().BroadcastIfSimulatedCell(__instance);
}

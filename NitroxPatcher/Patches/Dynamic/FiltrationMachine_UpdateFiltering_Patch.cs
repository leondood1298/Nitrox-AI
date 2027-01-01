using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the client simulating the base runs its filtration machines, as only its power use counts; it then broadcasts the timers.
/// </summary>
public sealed partial class FiltrationMachine_UpdateFiltering_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FiltrationMachine t) => t.UpdateFiltering());

    public static bool Prefix(FiltrationMachine __instance)
    {
        return Resolve<FiltrationMachines>().FiltersHere(__instance);
    }

    public static void Postfix(FiltrationMachine __instance)
    {
        Resolve<FiltrationMachines>().BroadcastIfSimulated(__instance);
    }
}

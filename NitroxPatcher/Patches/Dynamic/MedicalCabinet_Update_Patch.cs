using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The server stores that a cabinet has its next medkit, so that a player who joins later finds it there.
/// </summary>
public sealed partial class MedicalCabinet_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MedicalCabinet t) => t.Update());

    public static void Prefix(MedicalCabinet __instance, out bool __state)
    {
        __state = __instance.hasMedKit;
    }

    public static void Postfix(MedicalCabinet __instance, bool __state)
    {
        Resolve<MedicalCabinets>().Updated(__instance, __state);
    }
}

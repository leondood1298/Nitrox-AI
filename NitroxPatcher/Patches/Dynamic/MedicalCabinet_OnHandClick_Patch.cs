using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class MedicalCabinet_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MedicalCabinet t) => t.OnHandClick(default(GUIHand)));

    public static void Prefix(MedicalCabinet __instance)
    {
        Resolve<MedicalCabinets>().Clicking(__instance);
    }

    public static void Postfix(MedicalCabinet __instance)
    {
        Resolve<MedicalCabinets>().BroadcastState(__instance);
    }
}

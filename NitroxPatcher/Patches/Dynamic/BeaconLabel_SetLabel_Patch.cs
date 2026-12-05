using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Every way of entering a beacon's label ends in SetLabel, including VR keyboards that skip OnHandClick.
/// </summary>
public sealed partial class BeaconLabel_SetLabel_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BeaconLabel t) => t.SetLabel(default(string)));

    public static void Prefix(BeaconLabel __instance, out string __state)
    {
        __state = __instance.GetLabel();
    }

    public static void Postfix(BeaconLabel __instance, string __state)
    {
        Resolve<Beacons>().LabelSet(__instance, __state);
    }
}

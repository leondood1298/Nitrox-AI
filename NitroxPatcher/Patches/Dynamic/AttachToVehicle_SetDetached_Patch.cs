using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class AttachToVehicle_SetDetached_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AttachToVehicle t) => t.SetDetached());

    public static void Prefix(AttachToVehicle __instance)
    {
        Resolve<LavaLarvae>().Detaching(__instance);
    }
}

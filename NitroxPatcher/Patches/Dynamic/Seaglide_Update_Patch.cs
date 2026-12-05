using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

// A remote player's seaglide spins while they swim instead of following local input and draining its battery
public sealed partial class Seaglide_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Seaglide t) => t.Update());

    public static bool Prefix(Seaglide __instance)
    {
        return __instance.usingPlayer || !RemotePlayerToolLook.TryAnimateSeaglide(__instance);
    }
}

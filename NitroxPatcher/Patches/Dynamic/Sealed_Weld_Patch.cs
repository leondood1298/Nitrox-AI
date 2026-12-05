using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Laser cuts stop just short of open locally; the server adds up every player's cuts and says when it opens.
/// </summary>
public sealed partial class Sealed_Weld_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Sealed t) => t.Weld(default(float)));

    public static void Prefix(Sealed __instance, ref float amount, out float __state)
    {
        // Negative when the object was open already
        __state = __instance._sealed ? amount : -1f;
        if (__instance._sealed)
        {
            amount = Resolve<SealedCuts>().BeforeCut(__instance, amount);
        }
    }

    public static void Postfix(Sealed __instance, float __state)
    {
        if (__state < 0f || !__instance.TryGetIdOrWarn(out NitroxId id))
        {
            return;
        }

        if (__instance._sealed)
        {
            Resolve<SealedCuts>().Cut(__instance, id, __state);
        }
        else
        {
            // Opened by the server
            Resolve<Entities>().EntityMetadataChangedImmediately(__instance, id);
        }
    }
}

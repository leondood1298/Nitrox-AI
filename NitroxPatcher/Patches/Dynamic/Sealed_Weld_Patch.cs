using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A cut of the local player's laser cutter into something sealed: its own copy stops just short of open, the cut is
///     sent to be added up with those of the other players, and the server says when it is open (see <see cref="SealedCuts" />).
/// </summary>
public sealed partial class Sealed_Weld_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Sealed t) => t.Weld(default(float)));

    /// <param name="__state">The cut asked for, or a negative value when the object was open already.</param>
    public static void Prefix(Sealed __instance, ref float amount, out float __state)
    {
        // Weld runs every frame while a laser cutter is used, and does nothing once the object is open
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
            // Opened on the server's word: everyone gets the open state at once
            Resolve<Entities>().EntityMetadataChangedImmediately(__instance, id);
        }
    }
}

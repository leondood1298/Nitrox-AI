using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Sends a decoy launch only when the game launched one: an empty tube launches nothing.
/// </summary>
public sealed partial class CyclopsDecoyManager_TryLaunchDecoy_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CyclopsDecoyManager t) => t.TryLaunchDecoy());

    public static void Postfix(CyclopsDecoyManager __instance, bool __result)
    {
        if (__result && __instance.subRoot.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Cyclops>().BroadcastLaunchDecoy(id);
        }
    }
}

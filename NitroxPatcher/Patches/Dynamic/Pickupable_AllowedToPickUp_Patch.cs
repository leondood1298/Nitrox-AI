using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     An item in another player's propulsion cannon, or in the mouth of a Stalker they simulate, cannot be taken by hand.
/// </summary>
public sealed partial class Pickupable_AllowedToPickUp_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Pickupable t) => t.AllowedToPickUp());

    public static void Postfix(Pickupable __instance, ref bool __result)
    {
        __result = __result && Resolve<SimulationOwnership>().MayBeTakenByHand(__instance.gameObject);
    }
}

using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Stalker needs the item's lock before it picks it up, and the item it holds must follow its mouth.
/// </summary>
public sealed partial class CollectShiny_TryPickupShinyTarget_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CollectShiny t) => t.TryPickupShinyTarget());

    public static bool Prefix(CollectShiny __instance) => Resolve<StalkerShinyGrabs>().MayPickUp(__instance);

    public static void Postfix(CollectShiny __instance) => Resolve<StalkerShinyGrabs>().PickedUp(__instance);
}

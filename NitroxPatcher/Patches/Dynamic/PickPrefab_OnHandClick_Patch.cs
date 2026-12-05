using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Every client that picks a fruit or sample makes it anew: the server gives it to the first player (see <see cref="ItemSources" />).
/// </summary>
public sealed partial class PickPrefab_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PickPrefab t) => t.OnHandClick(default(GUIHand)));

    public static void Prefix(PickPrefab __instance)
    {
        Resolve<ItemSources>().Picking(__instance);
    }
}

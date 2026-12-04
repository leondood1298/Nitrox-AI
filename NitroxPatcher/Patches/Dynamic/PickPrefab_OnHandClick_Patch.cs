using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// </summary>
public sealed partial class PickPrefab_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PickPrefab t) => t.OnHandClick(default(GUIHand)));

    public static void Prefix(PickPrefab __instance)
    {
    }
}

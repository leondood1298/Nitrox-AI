using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// </summary>
public sealed partial class CrafterLogic_TryPickup_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CrafterLogic t) => t.TryPickup());

    public static void Prefix(CrafterLogic __instance)
    {
    }
}

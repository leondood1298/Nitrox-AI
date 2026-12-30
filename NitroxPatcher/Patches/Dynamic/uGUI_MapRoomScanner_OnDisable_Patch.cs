using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Keeps a scan going when the screen is disabled, which happens while the base has no power. A base that is still loading has none either,
/// so a joining player would cancel the scan for everyone.
/// </summary>
public sealed partial class uGUI_MapRoomScanner_OnDisable_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.OnDisable());

    public static bool Prefix() => false;
}

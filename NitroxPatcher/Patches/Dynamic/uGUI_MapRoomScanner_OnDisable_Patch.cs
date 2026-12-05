using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game stops a room's scan whenever its screen switches off, on every client, which would stop it for everyone.
///     A real loss of power is watched by <see cref="NitroxClient.GameLogic.MapRoomScans" /> on the simulating client instead.
/// </summary>
public sealed partial class uGUI_MapRoomScanner_OnDisable_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_MapRoomScanner t) => t.OnDisable());

    public static bool Prefix() => false;
}

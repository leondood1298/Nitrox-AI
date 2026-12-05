using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A door opened by a story goal marks its terminals as used when it is enabled, which is before its terminals are
///     spawned. Without this they would offer an empty slot beside the open door and take a tablet for nothing.
/// </summary>
public sealed partial class PrecursorKeyTerminal_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PrecursorKeyTerminal t) => t.Start());

    public static void Postfix(PrecursorKeyTerminal __instance)
    {
        PrecursorGlobalKeyActivator activator = __instance.GetComponentInParent<PrecursorGlobalKeyActivator>();
        if (activator && activator.isOpen)
        {
            __instance.slotted = true;
        }
    }
}

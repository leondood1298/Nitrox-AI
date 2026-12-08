using System.Reflection;
using NitroxClient.GameLogic.ChatUI;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Keeps DevConsole from reading its keys while the Nitrox chat input is selected.
/// </summary>
public sealed partial class DevConsole_Update_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((DevConsole t) => t.Update());

    // DevConsole.Update ignores its open keys only while one of the game's own input fields is selected
    public static bool Prefix() => !PlayerChatManager.Instance.IsChatSelected;
}

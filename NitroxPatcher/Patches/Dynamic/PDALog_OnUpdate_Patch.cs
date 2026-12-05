using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A server time correction can move the game time back: the log's clock then waits instead of marking entries as new once more.
/// </summary>
public sealed partial class PDALog_OnUpdate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => PDALog.OnUpdate());

    public static bool Prefix() => PdaNotifications.MayAdvanceLogClock();
}

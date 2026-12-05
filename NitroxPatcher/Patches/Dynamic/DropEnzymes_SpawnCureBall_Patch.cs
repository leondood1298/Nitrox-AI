using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only the client simulating a Sea Emperor baby makes its cure balls (see <see cref="EnzymeBalls" />).
/// </summary>
public sealed partial class DropEnzymes_SpawnCureBall_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DropEnzymes t) => t.SpawnCureBall());

    public static bool Prefix(DropEnzymes __instance)
    {
        return Resolve<EnzymeBalls>().MaySpawn(__instance);
    }
}

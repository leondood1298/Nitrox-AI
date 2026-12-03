using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A partition door opens for the other players inside a base as for this game's own (see <see cref="PartitionDoors" />).
/// </summary>
public sealed partial class BasePartitionDoor_GetState_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BasePartitionDoor t) => t.GetState());

    public static void Postfix(BasePartitionDoor __instance, ref bool __result)
    {
        if (!__result)
        {
            __result = PartitionDoors.OpensForRemotePlayer(__instance, Resolve<PlayerManager>());
        }
    }
}

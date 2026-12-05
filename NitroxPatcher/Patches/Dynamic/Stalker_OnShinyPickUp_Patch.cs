using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// What a Stalker picks up may have been dropped by a remote player
public sealed partial class Stalker_OnShinyPickUp_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Stalker t) => t.OnShinyPickUp(default(object)));

    public static void Prefix(object target) => Resolve<StalkerFriendships>().ShinyPickingUp(target);
}

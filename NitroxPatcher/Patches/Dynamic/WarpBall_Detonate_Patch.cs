using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// Only the client simulating the Warper brings creatures in, as entities; the ball's copies elsewhere just vanish
public sealed partial class WarpBall_Detonate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WarpBall t) => t.Detonate());

    public static void Prefix(WarpBall __instance)
    {
        // WarpBall.Detonate brings creatures in only once its detonation time has come
        if (!Resolve<SharedCreatureSpawns>().IsDecidedHere(__instance.warperGO))
        {
            __instance.detonationTime = float.MaxValue;
        }
    }
}

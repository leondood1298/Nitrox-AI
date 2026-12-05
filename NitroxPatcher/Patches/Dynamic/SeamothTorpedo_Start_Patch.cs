using System.Reflection;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// A remote player's torpedo plays its launch sound in Start, a frame after the shot was received: replay it as their sound
public sealed partial class SeamothTorpedo_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeamothTorpedo t) => t.Start());

    public static void Prefix(SeamothTorpedo __instance, out ReplayedSoundScope? __state)
    {
        __state = __instance.GetComponent<BulletManager.RemotePlayerBullet>() ? ReplayedSoundScope.Enter() : null;
    }

    public static void Finalizer(ReplayedSoundScope? __state)
    {
        __state?.Dispose();
    }
}

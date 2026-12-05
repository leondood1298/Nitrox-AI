using System;
using System.Reflection;
using Nitrox.Model.GameLogic.FMOD;
using NitroxClient.GameLogic.FMOD;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A synced world animation (a door, a moonpool docking) plays on every client, so its sound is each client's own and
///     not sent. See <see cref="WorldAnimationSounds" />.
/// </summary>
public sealed partial class AnimationSound_OnAnimationSound_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AnimationSound t) => t.OnAnimationSound(default(int)));

    public static void Prefix(AnimationSound __instance, int soundNum, out IDisposable __state)
    {
        FMODAsset asset = __instance.sounds != null && soundNum >= 0 && soundNum < __instance.sounds.Length ? __instance.sounds[soundNum] : null;
        __state = WorldAnimationSounds.Begin(__instance, asset, Resolve<FMODWhitelist>());
    }

    public static void Finalizer(IDisposable __state)
    {
        __state?.Dispose();
    }
}

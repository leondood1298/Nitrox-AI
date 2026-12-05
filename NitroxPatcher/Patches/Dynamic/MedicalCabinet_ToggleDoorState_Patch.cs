using System.Reflection;
using NitroxClient.GameLogic.FMOD;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A cabinet whose medkit a remote player took closes its door here later through Invoke, silently: that player sends the sound.
/// </summary>
public sealed partial class MedicalCabinet_ToggleDoorState_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MedicalCabinet t) => t.ToggleDoorState());

    public static void Prefix(MedicalCabinet __instance, out DelayedSilentReplay.Silence __state)
    {
        __state = DelayedSilentReplay.TakeMark(__instance);
    }

    public static void Finalizer(DelayedSilentReplay.Silence __state)
    {
        __state?.Dispose();
    }
}

using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class BasePowerRelay_PowerUpEvent_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BasePowerRelay t) => t.PowerUpEvent(default));

    public static bool Prefix(BasePowerRelay __instance) => Resolve<BasePowerRelayAudioSuppressor>().ShouldPlay(__instance, "audio_up");
}

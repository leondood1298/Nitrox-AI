using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

// A Cyclops' voice manager that spoke while its player left gets ready again, so its later warnings are heard
public sealed partial class VoiceNotificationManager_TryPlayNext_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((VoiceNotificationManager t) => t.TryPlayNext());

    public static void Postfix(VoiceNotificationManager __instance)
    {
        // TryPlayNext, run 5 s after a voice, returns without making it ready again when the player is not aboard;
        // every voice that is not forced then stays silent for good
        if (!__instance.ready && !__instance.IsInvoking(nameof(VoiceNotificationManager.TryPlayNext)))
        {
            __instance.ready = true;
        }
    }
}

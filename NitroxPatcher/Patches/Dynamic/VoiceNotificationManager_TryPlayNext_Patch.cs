using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Cyclops' voice manager that spoke while its player left gets ready again, so that its later warnings are heard
///     (see <see cref="Cyclops.IsVoiceManagerStuck" />).
/// </summary>
public sealed partial class VoiceNotificationManager_TryPlayNext_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((VoiceNotificationManager t) => t.TryPlayNext());

    public static void Postfix(VoiceNotificationManager __instance)
    {
        if (Cyclops.IsVoiceManagerStuck(__instance.ready, __instance.IsInvoking(nameof(VoiceNotificationManager.TryPlayNext))))
        {
            __instance.ready = true;
        }
    }
}

using System.Reflection;
using Story;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Remembers which message a click on the radio was made for. The game plays the head of its queue 1.25 s after the
///     click, and another player's click can play that message in the meantime.
/// </summary>
public sealed partial class Radio_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Radio t) => t.OnHandClick(default));

    public static void Prefix(Radio __instance)
    {
        // A click while the play is pending does nothing in Radio.OnHandClick, and must not change what that play is for
        if (__instance.IsInvoking(nameof(Radio.PlayRadioMessage)) || !StoryGoalManager.main || StoryGoalManager.main.pendingRadioMessages.Count == 0)
        {
            return;
        }
        Radio_PlayRadioMessage_Patch.ClickedMessage = StoryGoalManager.main.pendingRadioMessages[0];
    }
}

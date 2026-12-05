using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// Sends the colour at once, while the player is still editing the sign
public sealed partial class uGUI_SignInput_ToggleColor_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_SignInput t) => t.ToggleColor());

    public static void Postfix(uGUI_SignInput __instance)
    {
        Resolve<SignLabels>().BroadcastState(__instance);
    }
}

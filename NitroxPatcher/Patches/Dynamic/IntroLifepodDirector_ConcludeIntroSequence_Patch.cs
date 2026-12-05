using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The end of the intro fades the pod to emergency lighting even when it was repaired already, so the server's repair state is put back.
/// </summary>
public sealed partial class IntroLifepodDirector_ConcludeIntroSequence_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((IntroLifepodDirector t) => t.ConcludeIntroSequence());

    public static void Postfix()
    {
        Resolve<EscapePodRepairState>().ApplyAfterIntro();
    }
}

using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Reports a simulated creature's health while its poison or cold damage heals back, which the game does without LiveMixin.AddHealth.
/// </summary>
public sealed partial class LiveMixin_HealTempDamage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((LiveMixin t) => t.HealTempDamage(default));

    public static void Prefix(LiveMixin __instance, out float __state)
    {
        __state = __instance.tempDamage;
    }

    public static void Postfix(LiveMixin __instance, float __state)
    {
        if (__state > 0f && __instance.tempDamage != __state)
        {
            Resolve<CreatureHealthManager>().OnTempDamageHealed(__instance);
        }
    }
}

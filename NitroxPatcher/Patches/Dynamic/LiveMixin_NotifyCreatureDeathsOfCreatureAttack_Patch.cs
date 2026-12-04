using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Marks a creature's attack on a copy of a creature another player simulates, so that player tells the creature's death of it.
/// </summary>
public sealed partial class LiveMixin_NotifyCreatureDeathsOfCreatureAttack_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((LiveMixin t) => t.NotifyCreatureDeathsOfCreatureAttack());

    public static void Prefix(LiveMixin __instance)
    {
        Resolve<CreatureHealthManager>().OnCreatureAttack(__instance);
    }
}

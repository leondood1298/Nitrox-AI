using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A Mesmer taking or letting go of a remote player tells that player's client, however the game's hypnosis starts or ends.
/// </summary>
public sealed partial class PullCreatures_currentTarget_set_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((PullCreatures t) => t.currentTarget).SetMethod;

    public static void Prefix(PullCreatures __instance, GameObject value) => Resolve<CreatureEffects>().HypnosisTargetChanging(__instance, value);
}

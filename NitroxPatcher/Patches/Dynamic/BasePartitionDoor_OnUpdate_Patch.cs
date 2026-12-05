using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Every client moves a partition door for every player inside, so the door's sound is played locally and not sent.
/// </summary>
public sealed partial class BasePartitionDoor_OnUpdate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BasePartitionDoor t) => t.OnUpdate());

    /*
     * FMODUWE.PlayOneShot(...)  =>  BasePartitionDoor_OnUpdate_Patch.PlayHere(this.open ? this.soundOpen : this.soundClose, base.transform.position, 1f);
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward(new CodeMatch(OpCodes.Call, Reflect.Method(() => FMODUWE.PlayOneShot(default(FMODAsset), default(Vector3), default(float)))))
                                            .ThrowIfInvalid($"Could not find the door sound in {nameof(BasePartitionDoor)}.{nameof(BasePartitionDoor.OnUpdate)}")
                                            .SetOperandAndAdvance(Reflect.Method(() => PlayHere(default, default, default)))
                                            .InstructionEnumeration();
    }

    public static void PlayHere(FMODAsset asset, Vector3 position, float volume)
    {
        using (FMODSystem.SuppressSendingSounds())
        {
            FMODUWE.PlayOneShot(asset, position, volume);
        }
    }
}

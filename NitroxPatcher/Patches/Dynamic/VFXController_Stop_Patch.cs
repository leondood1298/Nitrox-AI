using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic.FMOD;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

// The broadcast of "Stop" cannot reach an effect's sound, which logged errors and kept playing
public sealed partial class VFXController_Stop_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((VFXController t) => t.Stop(default(int)));

    /*
     * REPLACE:
     * this.emitters[i].instanceGO.BroadcastMessage("Stop", SendMessageOptions.DontRequireReceiver);
     * BY:
     * VFXStopBroadcast.Broadcast(this.emitters[i].instanceGO, "Stop", SendMessageOptions.DontRequireReceiver);
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward(new CodeMatch(OpCodes.Callvirt, Reflect.Method((GameObject t) => t.BroadcastMessage(default, default(SendMessageOptions)))))
                                            .ThrowIfInvalid("Could not find the broadcast of Stop")
                                            .SetInstruction(new CodeInstruction(OpCodes.Call, Reflect.Method(() => VFXStopBroadcast.Broadcast(default, default, default))))
                                            .InstructionEnumeration();
    }
}

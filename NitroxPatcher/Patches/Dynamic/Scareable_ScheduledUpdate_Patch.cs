using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A fish only looks for what frightens it while a player is near it, and the game only asks about its own player: a
///     fish beside another player ignored them (and the Stalker or Reaper behind them) unless the simulating player was
///     near too. Any player near it counts now (<see cref="CreaturePlayers" />).
/// </summary>
public sealed partial class Scareable_ScheduledUpdate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Scareable t) => t.ScheduledUpdate());

    /*
     * REPLACE:
     * (Player.main.transform.position - base.transform.position).sqrMagnitude < updateRange * updateRange
     * BY:
     * (Scareable_ScheduledUpdate_Patch.NearestPlayerPosition(this) - base.transform.position).sqrMagnitude < ...
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward([
                                                new CodeMatch(OpCodes.Ldsfld, Reflect.Field(() => Player.main)),
                                                new CodeMatch(OpCodes.Callvirt, Reflect.Property((Component t) => t.transform).GetMethod),
                                                new CodeMatch(OpCodes.Callvirt, Reflect.Property((Transform t) => t.position).GetMethod)
                                            ])
                                            .ThrowIfInvalid("Player position not found in Scareable.ScheduledUpdate")
                                            .RemoveInstructions(3)
                                            .Insert([
                                                new CodeInstruction(OpCodes.Ldarg_0),
                                                new CodeInstruction(OpCodes.Call, Reflect.Method(() => NearestPlayerPosition(default)))
                                            ])
                                            .InstructionEnumeration();
    }

    public static Vector3 NearestPlayerPosition(Scareable scareable) => CreaturePlayers.NearestPosition(Resolve<PlayerManager>(), scareable.transform.position);
}

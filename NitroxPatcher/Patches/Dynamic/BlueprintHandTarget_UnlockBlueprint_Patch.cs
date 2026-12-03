using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Syncs DataBox (BlueprintHandTarget) usage across players.
/// When a player opens a DataBox to unlock a blueprint, this broadcasts the state to other players.
/// The 2 titanium a box of an already known blueprint gives are given once, whoever opened the box first (see
/// <see cref="ItemSources.ExpectReward" />).
/// </summary>
public sealed partial class BlueprintHandTarget_UnlockBlueprint_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BlueprintHandTarget t) => t.UnlockBlueprint());

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceReward(instructions, new CodeInstruction(OpCodes.Ldarg_0));
    }

    /// <summary>
    ///     Replaces the game's CraftData.AddToInventory of the reward by <see cref="AddReward" />, with the box loaded by
    ///     <paramref name="loadBox" /> as its last argument.
    /// </summary>
    internal static IEnumerable<CodeInstruction> ReplaceReward(IEnumerable<CodeInstruction> instructions, CodeInstruction loadBox)
    {
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, PDAScanner_Scan_Patch.REWARD_METHOD))
            {
                yield return loadBox;
                yield return new CodeInstruction(OpCodes.Call, ((Action<TechType, int, bool, bool, BlueprintHandTarget>)AddReward).Method);
                continue;
            }
            yield return instruction;
        }
    }

    public static void AddReward(TechType techType, int num, bool noMessage, bool spawnIfCantAdd, BlueprintHandTarget box)
    {
        if (box && box.TryGetNitroxId(out NitroxId id))
        {
            Resolve<ItemSources>().ExpectReward(techType, id, "reward", num);
        }
        CraftData.AddToInventory(techType, num, noMessage, spawnIfCantAdd);
    }

    public static void Postfix(BlueprintHandTarget __instance)
    {
        if (__instance.used && __instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Entities>().BroadcastMetadataUpdate(id, new BlueprintHandTargetMetadata(__instance.used));
        }
    }
}

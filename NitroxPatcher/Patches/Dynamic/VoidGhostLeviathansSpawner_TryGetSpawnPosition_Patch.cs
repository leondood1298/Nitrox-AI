using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The void brings in no more Ghosts around a player than the game's cap, counting those that other players' games
///     made (<see cref="SharedCreatureSpawns.MaySpawnVoidGhostNow" />). The spawner asks for a place only when it is about
///     to make one; with no place it makes none.
/// </summary>
public sealed partial class VoidGhostLeviathansSpawner_TryGetSpawnPosition_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((VoidGhostLeviathansSpawner t) => t.TryGetSpawnPosition(default, out Reflect.Ref<Vector3>.Field));

    public static bool Prefix(VoidGhostLeviathansSpawner __instance, Vector3 playerPosition, out Vector3 spawnPosition, ref bool __result)
    {
        spawnPosition = Vector3.zero;
        if (SharedCreatureSpawns.MaySpawnVoidGhostNow(__instance, playerPosition))
        {
            return true;
        }
        __result = false;
        return false;
    }
}

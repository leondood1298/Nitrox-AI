using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A leviathan grows aggressive towards the nearest vehicle any player pilots within its range, not only the one its
///     simulating player pilots. Only that game decides: a copy's aggression and target are not used.
/// </summary>
/// <remarks>
///     A Reaper already went for another player's Seamoth without this: its AggressiveWhenSeeTarget finds that player's
///     body and vehicle as targets like any other, and raises its aggression for them. This adds the extra aggression
///     and the targeting a piloted vehicle gets in the game.
/// </remarks>
public sealed partial class AggressiveToPilotingVehicle_UpdateAggression_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AggressiveToPilotingVehicle t) => t.UpdateAggression());

    public static bool Prefix(AggressiveToPilotingVehicle __instance)
    {
        if (__instance.TryGetNitroxId(out NitroxId creatureId) && !Resolve<SimulationOwnership>().HasAnyLockType(creatureId))
        {
            return false;
        }

        Vector3 position = __instance.transform.position;
        Vehicle? nearest = null;
        float nearestDistance = __instance.range;
        Player player = Player.main;
        if (player && player.GetMode() == Player.Mode.LockedPiloting)
        {
            Consider(player.GetVehicle(), position, ref nearest, ref nearestDistance);
        }
        foreach (RemotePlayer remotePlayer in Resolve<PlayerManager>().GetAll())
        {
            Consider(remotePlayer.Vehicle, position, ref nearest, ref nearestDistance);
        }

        if (nearest)
        {
            __instance.lastTarget.SetTarget(nearest.gameObject);
            __instance.creature.Aggression.Add(__instance.aggressionPerSecond * __instance.updateAggressionInterval);
        }
        return false;
    }

    private static void Consider(Vehicle? vehicle, Vector3 position, ref Vehicle? nearest, ref float nearestDistance)
    {
        if (!vehicle)
        {
            return;
        }
        float distance = Vector3.Distance(vehicle.transform.position, position);
        if (distance <= nearestDistance)
        {
            nearest = vehicle;
            nearestDistance = distance;
        }
    }
}

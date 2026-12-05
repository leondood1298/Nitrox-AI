using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A leviathan grows aggressive towards the nearest vehicle any player pilots within its range, not only the local
///     player's. Only the simulating client decides.
/// </summary>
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

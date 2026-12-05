using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Whether a client has the world around a global entity loaded, and so can simulate it in the background. The game holds
///     an unpiloted vehicle still while LargeWorldStreamer.IsRangeActiveAndBuilt is false around it (Vehicle.ShouldSetKinematic),
///     which needs clipmap level 0, at least 48 m in every axis direction. Seamoth and Prawn Suit clients report their
///     WorldSettledTracker instead; for the rest, a player within <see cref="LOADED_RANGE" />, with the level 0 cell, or inside counts.
/// </summary>
internal static class SimulationSurroundings
{
    // Awake exactly where the clipmap level with colliders is shown
    internal const int CELL_LEVEL = 0;

    // The 48 m the collider clipmap level reaches in every axis direction, less half of the 5 m built around a vehicle
    internal const float LOADED_RANGE = 45f;

    // The 64 m reach of the clipmap level plus one 16 m cell
    private const float CELL_LOOKUP_RANGE = 80f;

    internal static bool HasLoaded(Player player, GlobalRootEntity root, NitroxVector3 rootPosition)
    {
        if (IsCyclops(root))
        {
            return HasCyclopsAwake(player, root.Id, rootPosition);
        }
        if (!ReportsSurroundings(root))
        {
            return HasLoaded(player, root.Id, rootPosition);
        }
        // Nothing reported yet counts as no
        return player.HasFinishedInitialSync && player.ReportedVehicleSurroundings.Get(root.Id) == true && !IsSettledReportStale(player, rootPosition);
    }

    // A client reports "unsettled" only after 5 seconds; a player this far cannot have the world built around the vehicle
    internal const float SETTLED_REPORT_RANGE = 100f;

    private static bool IsSettledReportStale(Player player, NitroxVector3 rootPosition) =>
        player.HasReportedPosition && AxisDistance(player.CurrentPosition, rootPosition) > SETTLED_REPORT_RANGE;

    // Known from the tech type, so a vehicle nobody has reported yet is still one
    internal static bool ReportsSurroundings(Entity entity) => entity is VehicleEntity { TechType.Name: "Seamoth" or "Exosuit" };

    internal static ReportedSurroundingsState GetReportedState(Player player, Entity entity)
    {
        if (!ReportsSurroundings(entity))
        {
            return ReportedSurroundingsState.NOT_A_REPORTING_VEHICLE;
        }
        return player.ReportedVehicleSurroundings.Get(entity.Id) switch
        {
            true => ReportedSurroundingsState.SETTLED,
            false => ReportedSurroundingsState.UNSETTLED,
            null => ReportedSurroundingsState.NOT_REPORTED
        };
    }

    // The Cyclops' FreezeRigidbodyWhenFar.freezeDist: kinematic while the camera is farther and it is not above half that height
    internal const float CYCLOPS_FREEZE_DISTANCE = 48f;

    // A margin for the camera, which is not where the server has the player
    internal const float CYCLOPS_AWAKE_DISTANCE = 45f;

    internal static bool IsCyclops(Entity entity) => entity is VehicleEntity { TechType.Name: "Cyclops" };

    internal static bool HasCyclopsAwake(Player player, NitroxId cyclopsId, NitroxVector3 cyclopsPosition)
    {
        if (!player.HasFinishedInitialSync)
        {
            return false;
        }
        if (IsInside(player, cyclopsId))
        {
            return true;
        }
        if (!player.HasReportedPosition)
        {
            return false;
        }
        return cyclopsPosition.Y > CYCLOPS_FREEZE_DISTANCE / 2f || Distance(player.CurrentPosition, cyclopsPosition) <= CYCLOPS_AWAKE_DISTANCE;
    }

    internal static bool HasLoaded(Player player, NitroxId rootId, NitroxVector3 rootPosition)
    {
        if (!player.HasFinishedInitialSync)
        {
            return false;
        }
        if (IsInside(player, rootId))
        {
            return true;
        }
        // Until reported, a new player's position is the origin
        if (!player.HasReportedPosition)
        {
            return false;
        }
        float distance = AxisDistance(player.CurrentPosition, rootPosition);
        if (distance <= LOADED_RANGE)
        {
            return true;
        }
        return distance <= CELL_LOOKUP_RANGE && player.HasCellLoaded(new AbsoluteEntityCell(rootPosition, CELL_LEVEL));
    }

    internal static string DescribeLoaded(Player player, GlobalRootEntity root, NitroxVector3 rootPosition)
    {
        if (!HasLoaded(player, root, rootPosition))
        {
            return "none";
        }
        if (ReportsSurroundings(root))
        {
            return "settled";
        }
        if (IsInside(player, root.Id))
        {
            return "inside";
        }
        if (IsCyclops(root))
        {
            return "near";
        }
        return AxisDistance(player.CurrentPosition, rootPosition) <= LOADED_RANGE ? "box" : "cell";
    }

    internal static bool IsInside(Player player, NitroxId rootId) => player.SubRootId.HasValue && rootId.Equals(player.SubRootId.Value);

    // The game's streaming ranges are boxes
    internal static float AxisDistance(NitroxVector3 a, NitroxVector3 b) => Math.Max(Math.Abs(a.X - b.X), Math.Max(Math.Abs(a.Y - b.Y), Math.Abs(a.Z - b.Z)));

    internal static float Distance(NitroxVector3 a, NitroxVector3 b)
    {
        float x = a.X - b.X;
        float y = a.Y - b.Y;
        float z = a.Z - b.Z;
        return MathF.Sqrt(x * x + y * y + z * z);
    }

    // Someone inside it, else the nearest player with its surroundings loaded
    internal static Player? ChooseCandidate(GlobalRootEntity root, NitroxVector3 rootPosition, IReadOnlyList<Player> players)
    {
        Player? nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (Player player in players)
        {
            if (!HasLoaded(player, root, rootPosition))
            {
                continue;
            }
            if (IsInside(player, root.Id))
            {
                return player;
            }
            float distance = Distance(player.CurrentPosition, rootPosition);
            if (distance < nearestDistance)
            {
                nearest = player;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    // Somebody has to simulate it, so players without the surroundings loaded come last, not never
    internal static List<Player> OrderForDisconnect(GlobalRootEntity root, NitroxVector3 rootPosition, IEnumerable<Player> players)
    {
        List<(Player Player, int Rank, float Distance)> ranked = [];
        foreach (Player player in players)
        {
            int rank;
            if (HasLoaded(player, root, rootPosition))
            {
                rank = IsInside(player, root.Id) ? 0 : 1;
            }
            else
            {
                rank = player.HasFinishedInitialSync ? 2 : 3;
            }
            ranked.Add((player, rank, Distance(player.CurrentPosition, rootPosition)));
        }
        return [.. ranked.OrderBy(entry => entry.Rank).ThenBy(entry => entry.Distance).Select(entry => entry.Player)];
    }

    // Nobody simulates another player, nor what they carry
    internal static bool TryGetRoot(EntityRegistry entityRegistry, Entity entity, [NotNullWhen(true)] out GlobalRootEntity? root, out NitroxVector3 rootPosition)
    {
        Entity top = entity;
        bool carriedByPlayer = entity is PlayerEntity;
        // Bounded, in case parents ever form a loop
        for (int depth = 0; top.ParentId != null && depth < 64; depth++)
        {
            if (!entityRegistry.TryGetEntityById(top.ParentId, out Entity parent))
            {
                break;
            }
            top = parent;
            carriedByPlayer |= top is PlayerEntity;
        }
        if (!carriedByPlayer && top.ParentId == null && top is GlobalRootEntity globalRoot && IsHandOverRoot(globalRoot, out rootPosition))
        {
            root = globalRoot;
            return true;
        }
        root = null;
        rootPosition = default;
        return false;
    }

    internal static bool IsHandOverRoot(GlobalRootEntity root, out NitroxVector3 position)
    {
        position = default;
        // A radiation leak's transform is the origin, not its real place
        if (root is PlayerEntity or RadiationLeakEntity || root.Transform == null)
        {
            return false;
        }
        position = root.Transform.Position;
        return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }
}

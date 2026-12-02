using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Whether a player's game has the world around a global entity (a vehicle, a Cyclops, a base) loaded, and so can
///     simulate it in the background.
///     <para>
///         The game holds an unpiloted vehicle still (kinematic) while <c>LargeWorldStreamer.IsRangeActiveAndBuilt</c>
///         is false for a few metres around it (<c>Vehicle.ShouldSetKinematic</c>, <c>WorldSettledTracker</c>). That
///         asks for the clipmap level that has colliders, which is level 0 (clipmaps-*.json): 7 chunks of 16 m per side
///         around the camera, so at least 48 m in every axis direction. It also asks for the entity cells of levels 1
///         to 3 to be awake where such cells exist; those levels are shown by the larger clipmap levels 1 to 3. A cell
///         that does not exist counts as awake.
///     </para>
///     <para>
///         The games only report cells that exist, and open water often has none near the surface, which is where a
///         vehicle hangs. So a player has the surroundings when their position is within <see cref="LOADED_RANGE" /> in
///         every axis, or when they report the level 0 cell that holds the position (level 0 cells are woken by the same
///         clipmap level 0 and are only reported where they exist), or when they are inside the entity.
///     </para>
/// </summary>
internal static class SimulationSurroundings
{
    /// <summary>
    ///     The entity cell level whose cells are awake exactly where the clipmap level with colliders is shown.
    /// </summary>
    internal const int CELL_LEVEL = 0;

    /// <summary>
    ///     48 m, the least the collider level of the clipmap reaches from the camera in every axis direction, less half
    ///     of the 5 m the game asks to be built around a vehicle. Measured: a vehicle 33 m from its simulating player
    ///     fell, one 57 m away hung.
    /// </summary>
    internal const float LOADED_RANGE = 45f;

    /// <summary>
    ///     Beyond this no level 0 cell around the position can be awake in the player's game (64 m reach of the
    ///     clipmap level and one cell of 16 m), so the cell is not looked up.
    /// </summary>
    private const float CELL_LOOKUP_RANGE = 80f;

    /// <summary>
    ///     Whether <paramref name="player" /> has the surroundings of the global entity <paramref name="rootId" /> at
    ///     <paramref name="rootPosition" /> loaded. A player still loading the world has nothing loaded yet.
    /// </summary>
    internal static bool HasLoaded(Player player, NitroxId rootId, NitroxVector3 rootPosition)
    {
        if (!player.HasFinishedInitialSync)
        {
            return false;
        }
        // The player's game said it cannot simulate it here, whatever the distance says
        if (player.SimulationRefusals.HasRefused(rootId, player.Position, rootPosition))
        {
            return false;
        }
        if (IsInside(player, rootId))
        {
            return true;
        }
        // Until the game says where the player is, a new player's position is the origin and means nothing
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

    /// <summary>
    ///     Which clause of <see cref="HasLoaded" /> holds for the player, for the [OWN1] log: inside, box, cell, or
    ///     none (a disconnect hands an entity to somebody also when nobody has it loaded).
    /// </summary>
    internal static string DescribeLoaded(Player player, NitroxId rootId, NitroxVector3 rootPosition)
    {
        if (!HasLoaded(player, rootId, rootPosition))
        {
            return "none";
        }
        if (IsInside(player, rootId))
        {
            return "inside";
        }
        return AxisDistance(player.CurrentPosition, rootPosition) <= LOADED_RANGE ? "box" : "cell";
    }

    internal static bool IsInside(Player player, NitroxId rootId) => player.SubRootId.HasValue && rootId.Equals(player.SubRootId.Value);

    /// <summary>
    ///     The largest distance along one axis, the measure the game's streaming ranges are boxes of.
    /// </summary>
    internal static float AxisDistance(NitroxVector3 a, NitroxVector3 b) => Math.Max(Math.Abs(a.X - b.X), Math.Max(Math.Abs(a.Y - b.Y), Math.Abs(a.Z - b.Z)));

    internal static float Distance(NitroxVector3 a, NitroxVector3 b)
    {
        float x = a.X - b.X;
        float y = a.Y - b.Y;
        float z = a.Z - b.Z;
        return MathF.Sqrt(x * x + y * y + z * z);
    }

    /// <summary>
    ///     The player who should simulate the entity instead of its holder: someone inside it, else the nearest player
    ///     who has its surroundings loaded. Null when nobody has: the holder then keeps it, as nobody would do better.
    /// </summary>
    internal static Player? ChooseCandidate(NitroxId rootId, NitroxVector3 rootPosition, IReadOnlyList<Player> players)
    {
        Player? nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (Player player in players)
        {
            if (!HasLoaded(player, rootId, rootPosition))
            {
                continue;
            }
            if (IsInside(player, rootId))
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

    /// <summary>
    ///     The order in which players are offered an entity whose holder left. Somebody has to hold it: those inside it
    ///     and those with its surroundings loaded come first, then the others, the ones already in the world before the
    ///     ones still loading (see <see cref="EntitySimulation.PreferPlayersInTheWorld" />), each nearest first.
    /// </summary>
    internal static List<Player> OrderForDisconnect(NitroxId rootId, NitroxVector3 rootPosition, IEnumerable<Player> players)
    {
        List<(Player Player, int Rank, float Distance)> ranked = [];
        foreach (Player player in players)
        {
            int rank;
            if (HasLoaded(player, rootId, rootPosition))
            {
                rank = IsInside(player, rootId) ? 0 : 1;
            }
            else
            {
                rank = player.HasFinishedInitialSync ? 2 : 3;
            }
            ranked.Add((player, rank, Distance(player.CurrentPosition, rootPosition)));
        }
        return [.. ranked.OrderBy(entry => entry.Rank).ThenBy(entry => entry.Distance).Select(entry => entry.Player)];
    }

    /// <summary>
    ///     The entity at the top of <paramref name="entity" />'s parents if that is a global entity whose background
    ///     simulation follows the players near it, with its place in the world. Players are not: nobody simulates
    ///     another player, nor what they carry.
    /// </summary>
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

    /// <summary>
    ///     Whether a global entity without parent is handed over by this rule, and where it is.
    /// </summary>
    internal static bool IsHandOverRoot(GlobalRootEntity root, out NitroxVector3 position)
    {
        position = default;
        // The server does not know where a radiation leak is: its transform is the origin, a place players pass
        if (root is PlayerEntity or RadiationLeakEntity || root.Transform == null)
        {
            return false;
        }
        position = root.Transform.Position;
        return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }
}

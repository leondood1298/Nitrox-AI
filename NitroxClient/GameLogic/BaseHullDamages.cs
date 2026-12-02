using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Damage and repair of a base's cells (their health makes the leaks: Leakable springs one per lost part of the health,
///     and the flood follows the leaks).
///     <para>
///     Every hit on a cell counts once, in one game, which tells everyone the cell's new health as a
///     <see cref="BaseLeakEntity" /> (kept by the server, applied by every game through <see cref="BaseLeakManager" />):
///     a hit only one game deals (its player's or its own vehicle's, a creature or object it simulates) counts in that
///     game; a hit every game deals on its own copy (crush depth, an explosion of something nobody simulates) counts in
///     the game that holds the base. Before, only crush depth, which only the holder runs, was shared: an explosion or a
///     creature's hit on a cell stayed in the game where it happened.
///     </para>
/// </summary>
public sealed class BaseHullDamages(SimulationOwnership simulationOwnership, LiveMixinManager liveMixinManager, Entities entities)
{
    /// <summary>
    ///     Where a hit on a cell comes from, seen from this game.
    /// </summary>
    public enum HitSource
    {
        /// <summary>
        ///     Dealt by every game on its own copy (crush depth, no dealer, a dealer nobody simulates).
        /// </summary>
        World,

        /// <summary>
        ///     Dealt only here: this game's player, or something this game simulates.
        /// </summary>
        Local,

        /// <summary>
        ///     Dealt here by the copy of something another game simulates, which deals the hit itself.
        /// </summary>
        RemoteCopy
    }

    /// <summary>
    ///     Whether a hit changes the cell's health in this game (which then tells everyone).
    /// </summary>
    public static bool CountsHere(bool baseHeldHere, HitSource source)
    {
        return source switch
        {
            HitSource.Local => true,
            HitSource.World => baseHeldHere,
            _ => false
        };
    }

    /// <summary>
    ///     Called before LiveMixin.TakeDamage on a base cell.
    /// </summary>
    /// <returns>True if the hit changes the cell's health here.</returns>
    public bool TakesDamageHere(LiveMixin cell, GameObject dealer)
    {
        // Another game's count, applied here
        if (liveMixinManager.IsRemoteHealthChanging)
        {
            return true;
        }
        Base @base = cell.GetComponentInParent<Base>();
        if (!@base || !@base.TryGetNitroxId(out NitroxId baseId))
        {
            return true;
        }
        return CountsHere(simulationOwnership.HasAnyLockType(baseId), GetHitSource(dealer));
    }

    /// <summary>
    ///     Called after a cell's health changed in this game by its own count (a hit or a repair that is not the full
    ///     repair, which <see cref="LeakRepaired" /> reports): everyone is told the new health.
    /// </summary>
    public void Report(LiveMixin cell)
    {
        BaseHullStrength baseHullStrength = cell.GetComponentInParent<BaseHullStrength>();
        if (!baseHullStrength || !baseHullStrength.TryGetNitroxId(out NitroxId baseId) || !cell.TryGetComponent(out BaseCell baseCell))
        {
            return;
        }
        Int3 relativeCell = baseCell.cell - baseHullStrength.baseComp.anchor;
        BaseLeakManager baseLeakManager = baseHullStrength.gameObject.EnsureComponent<BaseLeakManager>();
        if (!baseLeakManager.TryGetAbsoluteCellId(baseCell.cell, out NitroxId leakId))
        {
            leakId = new NitroxId();
        }
        baseLeakManager.EnsureLeak(relativeCell, leakId, cell.health);

        if (!liveMixinManager.IsRemoteHealthChanging)
        {
            entities.BroadcastEntitySpawnedByClient(new BaseLeakEntity(cell.health, relativeCell.ToDto(), leakId, baseId), true);
        }
    }

    private HitSource GetHitSource(GameObject dealer)
    {
        if (!dealer)
        {
            return HitSource.World;
        }
        if (dealer == Player.mainObject)
        {
            return HitSource.Local;
        }
        if (dealer.GetComponentInParent<RemotePlayerIdentifier>())
        {
            return HitSource.RemoteCopy;
        }
        // A Seamoth's perimeter defense deals as its vehicle
        GameObject entity = dealer.GetComponent<ElectricalDefense>() && dealer.GetComponentInParent<Vehicle>() ? dealer.GetComponentInParent<Vehicle>().gameObject : dealer;
        if (entity.TryGetNitroxId(out NitroxId id) && simulationOwnership.HasAnyLockType(id))
        {
            return HitSource.Local;
        }
        // Vehicles and the Cyclops simulated by another player are moved by a MovementReplicator, other entities by RemotelyControlled
        if (entity.GetComponent<MovementReplicator>() || entity.GetComponent<RemotelyControlled>())
        {
            return HitSource.RemoteCopy;
        }
        return HitSource.World;
    }
}

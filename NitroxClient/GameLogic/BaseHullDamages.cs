using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Damage and repair of base cells. A hit counts on one client only, which broadcasts the cell's new health as a <see cref="BaseLeakEntity" />.
/// </summary>
public sealed class BaseHullDamages(SimulationOwnership simulationOwnership, LiveMixinManager liveMixinManager, Entities entities, CreatureHealthManager creatureHealthManager)
{
    /// <summary>
    ///     A hit only we deal counts here; a hit every client deals on its own copy (crush depth, an explosion) counts on the client simulating the base.
    /// </summary>
    public static bool CountsHere(bool baseHeldHere, CreatureHealthManager.HitSource source)
    {
        return source switch
        {
            CreatureHealthManager.HitSource.Local => true,
            CreatureHealthManager.HitSource.World => baseHeldHere,
            _ => false
        };
    }

    public bool TakesDamageHere(LiveMixin cell, GameObject dealer, DamageType type)
    {
        // A remote client's hit being applied
        if (liveMixinManager.IsRemoteHealthChanging)
        {
            return true;
        }
        Base @base = cell.GetComponentInParent<Base>();
        if (!@base || !@base.TryGetNitroxId(out NitroxId baseId))
        {
            return true;
        }
        return CountsHere(simulationOwnership.HasAnyLockType(baseId), creatureHealthManager.GetHitSource(dealer, type));
    }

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
}

using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class LiveMixin_TakeDamage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((LiveMixin t) => t.TakeDamage(default(float), default(Vector3), default(DamageType), default(GameObject)));

    public static bool Prefix(out float __state, LiveMixin __instance, float originalDamage, Vector3 position, DamageType type, GameObject dealer)
    {
        // Persist the previous health value
        __state = __instance.health;

        // A bite on this player by a creature another player simulates is reported by that player's game
        if (dealer && Resolve<CreatureAttacksOnPlayers>().IsLeftToSimulatingPlayer(__instance, dealer))
        {
            return false;
        }

        // Only the simulating player changes a creature's health (see CreatureHealthManager)
        if (CreatureHealthManager.IsHealthSynced(__instance, out NitroxId creatureId))
        {
            return Resolve<CreatureHealthManager>().ShouldApplyDamage(__instance, creatureId, originalDamage, position, type, dealer);
        }

        // Only the simulating player's game damages a Scanner Room camera (see MapRoomCameraStates)
        if (__instance.TryGetComponent(out MapRoomCamera camera))
        {
            return Resolve<MapRoomCameraStates>().ChangesHealthHere(camera);
        }

        // A hit on a base cell counts in one game, which tells everyone (see BaseHullDamages)
        if (__instance.GetComponent<BaseCell>())
        {
            return Resolve<BaseHullDamages>().TakesDamageHere(__instance, dealer, type);
        }

        LiveMixinManager liveMixinManager = Resolve<LiveMixinManager>();
        if (!liveMixinManager.IsWhitelistedUpdateType(__instance))
        {
            return true; // everyone should process this locally
        }

        // The simulating player's health update, played on this copy
        if (liveMixinManager.IsRemoteHealthChanging)
        {
            return true;
        }

        if (!__instance.TryGetNitroxId(out NitroxId vehicleId) || LiveMixinManager.IsDockedVehicleCollision(__instance, dealer))
        {
            return false;
        }

        // Only the simulating player changes a vehicle's or Cyclops' health; a hit only this game deals is sent there
        bool apply = Resolve<CreatureHealthManager>().ShouldApplyVehicleDamage(__instance, vehicleId, originalDamage, position, type, dealer);
        if (apply)
        {
            // Read if this hit destroys the vehicle (Vehicle_OnKill_Patch)
            liveMixinManager.LastAppliedVehicleHit = $"{originalDamage:0.#} {type} from {(dealer ? dealer.name : "no dealer")}";
        }
        return apply;
    }

    public static void Postfix(float __state, LiveMixin __instance, float originalDamage, DamageType type, GameObject dealer, bool __runOriginal)
    {
        if (!__runOriginal)
        {
            return;
        }

        if (__state != __instance.health && __instance.TryGetComponent(out MapRoomCamera camera))
        {
            Resolve<MapRoomCameraStates>().ReportIfChanged(camera);
            return;
        }

        // IsRemoteHealthChanging means we're replicating an action from the server
        if (Resolve<LiveMixinManager>().IsRemoteHealthChanging)
        {
            return;
        }

        // A base cell's health is shared as a BaseLeakEntity (see BaseHullDamages)
        if (__instance.GetComponent<BaseCell>())
        {
            if (__state != __instance.health)
            {
                Resolve<BaseHullDamages>().Report(__instance);
            }
            return;
        }

        // PvP damage is always 0 so we need to check for it before the regular case
        if (HandlePvP(__instance, dealer, originalDamage))
        {
            return;
        }

        // Other players' bodies take no damage here, so a creature's hit on one is passed on to that player (also an
        // explosion of a creature of this game, which names no dealer)
        Resolve<CreatureAttacksOnPlayers>().ReportIfHitOnRemotePlayer(__instance, dealer, originalDamage, type);

        // At this point, if the victim didn't take damage, there's no point in broadcasting it
        if (__state == __instance.health)
        {
            return;
        }

        Resolve<CreatureHealthManager>().OnHealthChanged(__instance);
        BroadcastDefaultTookDamage(__instance);
        BroadcastPlantHealth(__instance);
    }

    /// <summary>
    ///     A plant grown in a planter keeps its health on its seed's entity (PlantableMetadata), so that another player,
    ///     a player who comes later and a restart see it hurt as well.
    /// </summary>
    private static void BroadcastPlantHealth(LiveMixin liveMixin)
    {
        if (!liveMixin.TryGetComponent(out GrownPlant grownPlant) || !grownPlant.seed || !grownPlant.seed.TryGetNitroxId(out NitroxId seedId))
        {
            return;
        }
        PlantableMetadata metadata = Resolve<PlantableMetadataExtractor>().Extract(grownPlant.seed);
        if (metadata != null)
        {
            Resolve<IPacketSender>().Send(new EntityMetadataUpdate(seedId, metadata));
        }
    }

    private static bool HandlePvP(LiveMixin liveMixin, GameObject dealer, float damage)
    {
        if (!liveMixin.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier))
        {
            return false;
        }

        // Dealer must be the local player, and we need to know about the item they're holding
        if (dealer != Player.mainObject || !Inventory.main.GetHeldObject())
        {
            return false;
        }
        
        PvPAttack.AttackType attackType;
        switch (Inventory.main.GetHeldTool())
        {
            case HeatBlade:
                attackType = PvPAttack.AttackType.HeatbladeHit;
                break;
            case Knife:
                attackType = PvPAttack.AttackType.KnifeHit;
                break;
            default:
                // We don't want to send non-registered attacks
                return false;
        }

        Resolve<IPacketSender>().Send(new PvPAttack(remotePlayerIdentifier.RemotePlayer.SessionId, damage, attackType));
        return true;
    }

    private static void BroadcastDefaultTookDamage(LiveMixin liveMixin)
    {
        // A plant grown in a planter has no id of its own: its health goes with its seed (BroadcastPlantHealth)
        if (liveMixin.GetComponent<GrownPlant>())
        {
            return;
        }

        // Let others know if we have a lock on this entity
        if (liveMixin.TryGetIdOrWarn(out NitroxId id) && Resolve<SimulationOwnership>().HasAnyLockType(id))
        {
            Optional<EntityMetadata> metadata = Resolve<EntityMetadataManager>().Extract(liveMixin.gameObject);

            if (metadata.HasValue)
            {
                Resolve<Entities>().BroadcastMetadataUpdate(id, metadata.Value);
            }
        }
    }
}

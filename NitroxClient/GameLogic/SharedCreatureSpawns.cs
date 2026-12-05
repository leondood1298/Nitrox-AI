using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using Story;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic;

/// <summary>
///     Creatures the game makes outside the world's entities: Warpers, warped-in creatures (WarpBall.WarpIn), void Ghost
///     Leviathans and the Sea Emperor Juvenile. The client nearest the spawner makes each and announces it as an entity;
///     its end is sent as its destruction. A void Ghost is made by the client of the player it hunts.
/// </summary>
public sealed class SharedCreatureSpawns(SimulationOwnership simulationOwnership, IPacketSender packetSender, Items items, PlayerManager playerManager, Entities entities,
    EntityMetadataManager entityMetadataManager)
{
    private readonly EntityMetadataManager entityMetadataManager = entityMetadataManager;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly IPacketSender packetSender = packetSender;
    private readonly Items items = items;
    private readonly PlayerManager playerManager = playerManager;
    private readonly Entities entities = entities;

    public static bool IsNearest(float localDistance, IEnumerable<float> otherDistances)
    {
        foreach (float otherDistance in otherDistances)
        {
            if (otherDistance < localDistance)
            {
                return false;
            }
        }
        return true;
    }

    public static NitroxId GetJuvenileId(float spawnerX, float spawnerY, float spawnerZ)
    {
        string key = string.Join(":", "JuvenileEmperorSpawner", Rounded(spawnerX), Rounded(spawnerY), Rounded(spawnerZ));
        using MD5 md5 = MD5.Create();
        return new NitroxId(new System.Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(key))));
    }

    // WarpedInCreature.warpOutTime is in Time.time, which each client counts from its own start: it travels in game time
    public static double GetWarpOutGameTime(float warpOutTime, float timeNow, double gameTimeNow) => gameTimeNow + (warpOutTime - timeNow);

    public static float GetWarpOutLocalTime(double warpOutGameTime, double gameTimeNow, float timeNow) => timeNow + (float)(warpOutGameTime - gameTimeNow);

    public void ApplyWarpOutTime(GameObject creature, double warpOutGameTime)
    {
        if (!DayNightCycle.main)
        {
            return;
        }
        WarpedInCreature warpedInCreature = creature.EnsureComponent<WarpedInCreature>();
        if (warpedInCreature.warpInTime < 0f)
        {
            warpedInCreature.warpInTime = Time.time;
        }
        // Not 0, which WarpedInCreature.Update reads as no time at all
        warpedInCreature.warpOutTime = Mathf.Max(GetWarpOutLocalTime(warpOutGameTime, DayNightCycle.main.timePassed, Time.time), 0.01f);
    }

    public bool MaySpawnAt(Vector3 position)
    {
        if (!Player.main)
        {
            return false;
        }
        List<float> otherDistances = [];
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            if (remotePlayer.Body)
            {
                otherDistances.Add(Vector3.Distance(remotePlayer.Body.transform.position, position));
            }
        }
        return IsNearest(Vector3.Distance(Player.main.transform.position, position), otherDistances);
    }

    public void Announce(GameObject creature)
    {
        if (!creature || creature.TryGetNitroxId(out _))
        {
            return;
        }
        items.Dropped(creature);
    }

    /// <summary>
    ///     Its template has no PrefabIdentifier, so it goes with <see cref="NitroxClassIds.VOID_GHOST_LEVIATHAN" /> (see
    ///     <see cref="CreateVoidGhostCopy" />), as a global root entity since the game keeps it outside the cells.
    /// </summary>
    public void AnnounceVoidGhost(GhostLeviatanVoid ghost)
    {
        GameObject creature = ghost.gameObject;
        if (creature.TryGetNitroxId(out _))
        {
            return;
        }
        NitroxId id = NitroxEntity.GenerateNewId(creature);
        GlobalRootEntity entity = CreateVoidGhostEntity(id, creature.transform.ToLocalDto(), entityMetadataManager.Extract(creature).OrNull());
        // The client that made it hunts with it and removes it (MayUpdateVoidGhost)
        simulationOwnership.TakeOwnership(id, SimulationLockType.TRANSIENT, true);
        packetSender.Send(new EntitySpawnedByClient(entity, true, true));
    }

    public static GlobalRootEntity CreateVoidGhostEntity(NitroxId id, NitroxTransform transform, EntityMetadata metadata)
    {
        return new GlobalRootEntity(transform, GlobalRootEntity.GLOBAL_ROOT_LEVEL, NitroxClassIds.VOID_GHOST_LEVIATHAN, false, id, TechType.GhostLeviathan.ToDto(), metadata, null, []);
    }

    // The spawner's cap counts every living Ghost within GhostLeviatanVoid.maxDistanceToPlayer, whichever client made it
    public static bool MaySpawnVoidGhost(IEnumerable<float> livingGhostDistances, float inPlayDistance, int maxSpawns)
    {
        int inPlay = 0;
        foreach (float distance in livingGhostDistances)
        {
            if (distance <= inPlayDistance)
            {
                inPlay++;
            }
        }
        return inPlay < maxSpawns;
    }

    public static bool MaySpawnVoidGhostNow(VoidGhostLeviathansSpawner spawner, Vector3 playerPosition)
    {
        List<float> distances = [];
        float inPlayDistance = 0f;
        foreach (GhostLeviatanVoid ghost in Object.FindObjectsOfType<GhostLeviatanVoid>())
        {
            inPlayDistance = Mathf.Max(inPlayDistance, ghost.maxDistanceToPlayer);
            if (!ghost.liveMixin || ghost.liveMixin.IsAlive())
            {
                distances.Add(Vector3.Distance(ghost.transform.position, playerPosition));
            }
        }
        if (MaySpawnVoidGhost(distances, inPlayDistance, spawner.maxSpawns))
        {
            return true;
        }
        spawner.timeNextSpawn = Time.time + spawner.spawnInterval;
        return false;
    }

    /// <returns>Null if this client has no void spawner yet.</returns>
    public static GameObject CreateVoidGhostCopy(NitroxId id)
    {
        VoidGhostLeviathansSpawner spawner = VoidGhostLeviathansSpawner.main;
        if (!spawner || !spawner.ghostLeviathanPrefab)
        {
            Log.Error($"[{nameof(SharedCreatureSpawns)}] Cannot make the void Ghost Leviathan {id}: this game has no {nameof(VoidGhostLeviathansSpawner)}");
            return null;
        }
        return GameObjectExtensions.InstantiateWithId(spawner.ghostLeviathanPrefab, id);
    }

    public void Ending(GameObject creature)
    {
        if (creature && creature.TryGetNitroxId(out NitroxId creatureId) && simulationOwnership.HasAnyLockType(creatureId))
        {
            packetSender.Send(new EntityDestroyed(creatureId));
        }
    }

    public bool IsDecidedHere(GameObject creature)
    {
        return !creature || !creature.TryGetNitroxId(out NitroxId creatureId) || simulationOwnership.HasAnyLockType(creatureId);
    }

    // A remote Warper's ball only warps the local player; the rest is moved on the client simulating the Warper
    public bool MayWarp(WarpBall warpBall, GameObject target)
    {
        if (IsDecidedHere(warpBall.warperGO))
        {
            return true;
        }
        return Player.main && target == Player.main.gameObject;
    }

    /// <summary>
    ///     GhostLeviatanVoid.UpdateVoidBehaviour hunts the local player and removes the leviathan once that player is far:
    ///     only the simulating client runs it, and sends its removal.
    /// </summary>
    public bool MayUpdateVoidGhost(GhostLeviatanVoid ghost)
    {
        if (!IsDecidedHere(ghost.gameObject))
        {
            return false;
        }
        // The game's own test, after which it destroys the leviathan
        if (!Player.main || Vector3.Distance(Player.main.transform.position, ghost.transform.position) > ghost.maxDistanceToPlayer)
        {
            Ending(ghost.gameObject);
        }
        return true;
    }

    // Replaces JuvenileEmperorSpawner.Start
    public IEnumerator SpawnJuvenile(JuvenileEmperorSpawner spawner)
    {
        // The completed goals and the entities of the spawner's cell are known once the initial sync is done
        while (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || entities.SpawningEntities)
        {
            yield return null;
        }
        StoryGoalManager goals = StoryGoalManager.main;
        if (!spawner || !goals || !goals.IsGoalComplete(spawner.listenForBabiesSpawnedOutsideGoal))
        {
            yield break;
        }
        Vector3 position = spawner.transform.position;
        NitroxId juvenileId = GetJuvenileId(position.x, position.y, position.z);
        if (entities.IsKnownEntity(juvenileId) || NitroxEntity.TryGetObjectFrom(juvenileId, out GameObject _) || !MaySpawnAt(position))
        {
            Object.Destroy(spawner.gameObject);
            yield break;
        }

        CoroutineTask<GameObject> task = AddressablesUtility.InstantiateAsync(spawner.juvenileEmporerPrefabReference.RuntimeKey as string, null, position, spawner.transform.rotation, true);
        yield return task;
        GameObject juvenile = task.GetResult();
        if (juvenile)
        {
            NitroxEntity.SetNewId(juvenile, juvenileId);
            items.Dropped(juvenile);
        }
        if (spawner)
        {
            Object.Destroy(spawner.gameObject);
        }
    }

    private static string Rounded(float value)
    {
        return ((int)System.Math.Round(value)).ToString(CultureInfo.InvariantCulture);
    }
}

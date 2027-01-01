using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using Story;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     The Sea Emperor babies outside the prison (SeaEmperorBabiesSpawner), made once as entities by the client with the
///     exclusive lock on the spawner's claim id. Each baby and its cure ball have an id fixed by the spawn point.
/// </summary>
public class SeaEmperorBabies
{
    private const float CLAIM_RETRY_INTERVAL = 5f;

    private readonly Entities entities;
    private readonly SimulationOwnership simulationOwnership;
    private readonly Items items;
    private readonly CreatureInfections creatureInfections;

    private readonly HashSet<NitroxId> outsideBabyIds = [];

    public SeaEmperorBabies(Entities entities, SimulationOwnership simulationOwnership, Items items, CreatureInfections creatureInfections)
    {
        this.entities = entities;
        this.simulationOwnership = simulationOwnership;
        this.items = items;
        this.creatureInfections = creatureInfections;
    }

    /// <summary>
    ///     Replaces SeaEmperorBabiesSpawner.Start.
    /// </summary>
    public IEnumerator Spawn(SeaEmperorBabiesSpawner spawner)
    {
        // The completed goals are known once the initial sync is done
        while (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            yield return null;
        }
        StoryGoalManager goals = StoryGoalManager.main;
        if (!goals || !goals.IsGoalComplete(spawner.listenForBabiesLeftPrisonGoal))
        {
            // Like the game: the babies appear the next time the spawner loads after they left
            yield break;
        }

        Vector3 spawnerPosition = spawner.transform.position;
        NitroxId claimId = SeaEmperorBabyRules.GetClaimId(spawnerPosition.x, spawnerPosition.y, spawnerPosition.z);
        while (spawner && !goals.IsGoalComplete(spawner.babiesSpawnedGoal.key))
        {
            if (!simulationOwnership.HasExclusiveLock(claimId))
            {
                bool? acquired = null;
                simulationOwnership.RequestSimulationLock(new LockRequest<SpawnerClaim>(claimId, SimulationLockType.EXCLUSIVE, (_, lockAcquired, _) => acquired = lockAcquired, new SpawnerClaim()));
                while (acquired == null)
                {
                    yield return null;
                }
                if (!acquired.Value)
                {
                    yield return new WaitForSeconds(CLAIM_RETRY_INTERVAL);
                    continue;
                }
            }

            // Babies made earlier come with the spawner's cell: they must not be made again
            while (entities.SpawningEntities)
            {
                yield return null;
            }
            bool allMade = true;
            for (int i = 0; i < spawner.spawnPoints.Length; i++)
            {
                if (!spawner || !simulationOwnership.HasExclusiveLock(claimId))
                {
                    allMade = false;
                    break;
                }
                NitroxId babyId = SeaEmperorBabyRules.GetBabyId(spawnerPosition.x, spawnerPosition.y, spawnerPosition.z, i);
                if (IsPresent(babyId))
                {
                    continue;
                }
                NitroxId ballId = SeaEmperorBabyRules.GetCureBallId(spawnerPosition.x, spawnerPosition.y, spawnerPosition.z, i);
                yield return MakeBaby(spawner, spawner.spawnPoints[i], babyId, ballId);
                allMade &= IsPresent(babyId);
            }

            if (spawner && allMade)
            {
                // Shared, so the other clients' spawners stop waiting
                spawner.babiesSpawnedGoal.Trigger();
                break;
            }
            yield return new WaitForSeconds(CLAIM_RETRY_INTERVAL);
        }

        if (spawner)
        {
            Object.Destroy(spawner.gameObject);
        }
    }

    /// <summary>
    ///     An outside baby must not swim to its mother (SeaEmperorBaby_Start_Patch).
    /// </summary>
    public bool IsOutsideBaby(SeaEmperorBaby baby)
    {
        return baby.TryGetNitroxId(out NitroxId babyId) && outsideBabyIds.Contains(babyId);
    }

    /// <summary>
    ///     A baby entity drops on the simulating client's timer only, so its drops are counted once.
    /// </summary>
    public bool MayDrop(DropEnzymes dropEnzymes)
    {
        SeaEmperorBaby baby = dropEnzymes.GetComponentInParent<SeaEmperorBaby>();
        return !baby || !baby.TryGetNitroxId(out NitroxId babyId) || simulationOwnership.HasAnyLockType(babyId);
    }

    public void OnDropped(DropEnzymes dropEnzymes)
    {
        SeaEmperorBaby baby = dropEnzymes.GetComponentInParent<SeaEmperorBaby>();
        if (baby && baby.TryGetNitroxId(out NitroxId babyId) && outsideBabyIds.Contains(babyId) && simulationOwnership.HasAnyLockType(babyId))
        {
            entities.BroadcastMetadataUpdate(babyId, Extract(baby));
        }
    }

    public SeaEmperorBabyMetadata? Extract(SeaEmperorBaby baby)
    {
        if (!IsOutsideBaby(baby))
        {
            return null;
        }
        DropEnzymes dropEnzymes = baby.dropEnzymes;
        return new SeaEmperorBabyMetadata(baby.transform.localScale.x, dropEnzymes.spawnCount, dropEnzymes.spawnLimit, creatureInfections.GetDecidedAmount(baby),
                                          creatureInfections.GetDecidedEnzymeEndTime(baby));
    }

    public void Apply(GameObject gameObject, SeaEmperorBabyMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out SeaEmperorBaby baby))
        {
            Log.Error($"[{nameof(SeaEmperorBabies)}] Could not find {nameof(SeaEmperorBaby)} on {gameObject.name}");
            return;
        }
        if (gameObject.TryGetNitroxId(out NitroxId babyId))
        {
            outsideBabyIds.Add(babyId);
        }
        // What SeaEmperorBabiesSpawner sets up, with the drops made so far
        baby.SetScale(metadata.Scale);
        DropEnzymes dropEnzymes = baby.dropEnzymes;
        dropEnzymes.spawnLimit = metadata.DropLimit;
        dropEnzymes.spawnCount = metadata.DropCount;
        // DropEnzymes.Update disables itself at the limit
        dropEnzymes.enabled = metadata.DropLimit <= 0 || metadata.DropCount < metadata.DropLimit;
        creatureInfections.ApplyReceived(gameObject, metadata);
    }

    private IEnumerator MakeBaby(SeaEmperorBabiesSpawner spawner, Transform spawnPoint, NitroxId babyId, NitroxId ballId)
    {
        CoroutineTask<GameObject> babyTask = AddressablesUtility.InstantiateAsync(spawner.babyEmporerPrefabReference.RuntimeKey as string, null, spawnPoint.position, spawnPoint.rotation, true);
        yield return babyTask;
        GameObject babyObject = babyTask.GetResult();
        if (!babyObject)
        {
            yield break;
        }
        // Arrived from the server meanwhile
        if (IsPresent(babyId) || !babyObject.TryGetComponent(out SeaEmperorBaby baby))
        {
            Object.Destroy(babyObject);
            yield break;
        }

        // Before its Start, which must not send it to its mother and must find that we simulate it
        NitroxEntity.SetNewId(babyObject, babyId);
        outsideBabyIds.Add(babyId);
        simulationOwnership.TakeOwnership(babyId, SimulationLockType.TRANSIENT, true);

        baby.SetScale(spawner.babyScale);
        baby.dropEnzymes.enabled = true;
        baby.dropEnzymes.spawnLimit = SeaEmperorBabyRules.OUTSIDE_DROP_LIMIT;
        GameObject ball = null;
        if (!IsPresent(ballId))
        {
            Vector3 ballPosition = baby.transform.position - baby.transform.forward * 3f;
            CoroutineTask<GameObject> ballTask = AddressablesUtility.InstantiateAsync(baby.dropEnzymes.enzymePrefabReference.RuntimeKey as string, null, ballPosition, Quaternion.identity, true);
            yield return ballTask;
            ball = ballTask.GetResult();
        }
        LargeWorldEntity.Register(babyObject);

        // The ball before the baby: an announced baby is never made again, a ball made again keeps its id
        if (ball)
        {
            LargeWorldEntity.Register(ball);
            NitroxEntity.SetNewId(ball, ballId);
            items.Dropped(ball, TechType.EnzymeCureBall);
        }

        if (!babyObject.TryGetComponent(out PrefabIdentifier prefabIdentifier))
        {
            Log.Error($"[{nameof(SeaEmperorBabies)}] Sea Emperor baby {babyId} has no {nameof(PrefabIdentifier)}");
            yield break;
        }
        int level = babyObject.TryGetComponent(out LargeWorldEntity largeWorldEntity) ? (int)largeWorldEntity.cellLevel : 0;
        WorldEntity entity = new(babyObject.transform.ToWorldDto(), level, prefabIdentifier.ClassId, false, babyId, TechType.SeaEmperorBaby.ToDto(), Extract(baby), null, []);
        entities.BroadcastEntitySpawnedByClient(entity);
        entities.MarkAsSpawned(entity);
    }

    private bool IsPresent(NitroxId entityId)
    {
        return entities.IsKnownEntity(entityId) || NitroxEntity.TryGetObjectFrom(entityId, out GameObject _);
    }

    private sealed class SpawnerClaim : LockRequestContext
    {
    }
}

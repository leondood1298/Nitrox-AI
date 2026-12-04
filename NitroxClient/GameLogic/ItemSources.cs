using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Remembers where the next new items come from, so their pickup or drop names an <see cref="ItemSource" /> and the
///     server gives an item two clients took at once to one of them. The game makes such items a few frames after the click.
/// </summary>
public class ItemSources
{
    public const float EXPECTATION_LIFETIME = 10f;

    // Health one hit of a drill arm takes from a deposit's chunk (Drillable.OnDrill)
    private const float DRILL_HIT_DAMAGE = 5f;

    private readonly Func<float> clock;
    private readonly List<Expectation> expectations = [];

    public ItemSources() : this(() => Time.realtimeSinceStartup)
    {
    }

    internal ItemSources(Func<float> clock)
    {
        this.clock = clock;
    }

    // With more than one, each gets its own token: the n-th item is the same item on every client
    public void Expect(TechType techType, NitroxId sourceId, string token, int count = 1)
    {
        Add(new Expectation(techType, ItemSourceUse.PICKUP, sourceId, token, count, clock(), false));
    }

    // One reward (the titanium of a known blueprint's fragment): the first client to claim the source gets all of it
    public void ExpectReward(TechType techType, NitroxId sourceId, string token, int count)
    {
        Add(new Expectation(techType, ItemSourceUse.PICKUP, sourceId, token, count, clock(), true));
    }

    // Items of any kind (an outcrop's resources, a time capsule's items): the first client to claim the source gets all of them
    public void ExpectAny(ItemSourceUse use, NitroxId sourceId, string token, int count)
    {
        Add(new Expectation(TechType.None, use, sourceId, token, count, clock(), false));
    }

    public ItemSource? Take(TechType techType, ItemSourceUse use)
    {
        float now = clock();
        expectations.RemoveAll(expectation => expectation.Remaining <= 0 || now - expectation.Time > EXPECTATION_LIFETIME);

        // An announcement of the item's own kind comes before one of any kind
        Expectation? match = expectations.Find(expectation => expectation.TechType == techType && expectation.Use == use) ??
                             expectations.Find(expectation => expectation.TechType == TechType.None && expectation.Use == use);
        if (match == null)
        {
            return null;
        }

        // Items of any kind differ between clients (each rolls an outcrop's drops), so they all share the token
        bool shared = match.WholeReward || match.Count == 1 || match.TechType == TechType.None;
        string token = shared ? match.Token : $"{match.Token}:{match.Count - match.Remaining}";
        match.Remaining--;
        return new ItemSource(match.SourceId, token);
    }

    public void Picking(PickPrefab pickPrefab)
    {
        if (!pickPrefab.AllowedToPickUp())
        {
            return;
        }
        if (pickPrefab.TryGetReference(out FruitPlant fruitPlant) && fruitPlant.fruits != null)
        {
            int index = Array.IndexOf(fruitPlant.fruits, pickPrefab);
            if (fruitPlant.TryGetNitroxId(out NitroxId plantId) ||
                (fruitPlant.TryGetComponent(out GrownPlant grownPlant) && grownPlant.seed && grownPlant.seed.TryGetNitroxId(out plantId)))
            {
                Expect(pickPrefab.pickTech, plantId, $"fruit{index}");
            }
            return;
        }
        // A planted plant picked whole (a Marblemelon) is a pick on the grown plant, which has no id: its seed stands for it
        if (pickPrefab.TryGetNitroxId(out NitroxId pickId) || TryGetPlantedSeedId(pickPrefab, out pickId))
        {
            Expect(pickPrefab.pickTech, pickId, "pick");
        }
    }

    public static bool TryGetPlantedSeedId(PickPrefab pickPrefab, [NotNullWhen(true)] out NitroxId? seedId)
    {
        if (pickPrefab.TryGetComponent(out GrownPlant grownPlant) && grownPlant.seed && grownPlant.seed.TryGetNitroxId(out seedId))
        {
            return true;
        }
        seedId = null;
        return false;
    }

    public void Breaking(BreakableResource breakable)
    {
        if (!breakable.broken && breakable.TryGetNitroxId(out NitroxId id))
        {
            // Every chance can drop one resource, and a default one is dropped when no chance did
            ExpectAny(ItemSourceUse.DROP, id, "break", breakable.numChances + 1);
        }
    }

    public void Drilling(Drillable drillable, Vector3 position)
    {
        if (drillable.resources.Length == 0 || !drillable.TryGetNitroxId(out NitroxId id))
        {
            return;
        }
        int chunk = drillable.FindClosestMesh(position, out Vector3 _);
        if (HitBreaksChunk(drillable.health[chunk]))
        {
            ExpectAny(ItemSourceUse.DROP, id, $"chunk{chunk}", drillable.maxResourcesToSpawn);
        }
    }

    internal static bool HitBreaksChunk(float health)
    {
        return health > 0f && health <= DRILL_HIT_DAMAGE;
    }

    private void Add(Expectation expectation)
    {
        if (expectation.Count <= 0)
        {
            return;
        }
        // A second click on the same source before its item arrived announces the same items again
        expectations.RemoveAll(other => other.SourceId == expectation.SourceId && other.Token == expectation.Token && other.TechType == expectation.TechType);
        expectations.Add(expectation);
    }

    private sealed class Expectation(TechType techType, ItemSourceUse use, NitroxId sourceId, string token, int count, float time, bool wholeReward)
    {
        public bool WholeReward { get; } = wholeReward;
        public TechType TechType { get; } = techType;
        public ItemSourceUse Use { get; } = use;
        public NitroxId SourceId { get; } = sourceId;
        public string Token { get; } = token;
        public int Count { get; } = count;
        public float Time { get; } = time;
        public int Remaining { get; set; } = count;
    }
}

public enum ItemSourceUse
{
    PICKUP,
    DROP
}

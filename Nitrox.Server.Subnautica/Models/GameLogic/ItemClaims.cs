using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Decides who gets an item when two clients take it at the same moment: the first to tell the server gets it, the others are corrected.
///     An item another player holds may not be taken by anyone else; for items made from a source the first claim wins.
/// </summary>
internal sealed class ItemClaims
{
    public static readonly TimeSpan SOURCE_CLAIM_LIFETIME = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     How long a fabricator's result is kept for the player who crafted it once it is done.
    /// </summary>
    public static readonly TimeSpan CRAFT_RESERVATION = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     How long, in game time, a picked fruit cannot be reported grown back. Game time, so a time skip (bed, time command) ends it.
    /// </summary>
    public static readonly TimeSpan RECENT_PICK = TimeSpan.FromSeconds(10);

    private const string SOMEONE = "Someone";

    private readonly EntityRegistry entityRegistry;
    private readonly PlayerManager playerManager;

    // Real time: claims race packets of one moment, and a time skip must not make them older
    private readonly Func<TimeSpan> clock;
    private readonly Func<TimeSpan> gameClock;

    private readonly Lock locker = new();
    private readonly Dictionary<(NitroxId SourceId, string Token), SourceClaim> sourceClaims = [];
    private readonly Dictionary<(NitroxId SourceId, string PlayerName), TimeSpan> lostClaims = [];
    private readonly Dictionary<NitroxId, Craft> crafts = [];
    private readonly Dictionary<(NitroxId ParentId, string Slot), string> slotInstallers = [];
    private readonly Dictionary<(NitroxId PlantId, int FruitIndex), TimeSpan> recentPicks = [];

    public ItemClaims(EntityRegistry entityRegistry, PlayerManager playerManager, TimeService timeService) : this(entityRegistry, playerManager, CreateClock(), () => timeService.GameTime)
    {
    }

    internal ItemClaims(EntityRegistry entityRegistry, PlayerManager playerManager) : this(entityRegistry, playerManager, CreateClock())
    {
    }

    internal ItemClaims(EntityRegistry entityRegistry, PlayerManager playerManager, Func<TimeSpan> clock) : this(entityRegistry, playerManager, clock, clock)
    {
    }

    internal ItemClaims(EntityRegistry entityRegistry, PlayerManager playerManager, Func<TimeSpan> clock, Func<TimeSpan> gameClock)
    {
        this.entityRegistry = entityRegistry;
        this.playerManager = playerManager;
        this.clock = clock;
        this.gameClock = gameClock;
    }

    public bool TryGetOtherHolder(Entity entity, Player sender, [NotNullWhen(true)] out string? holderName)
    {
        NitroxId? holderId = FindHoldingPlayerId(entity);
        if (holderId == null || holderId == sender.GameObjectId)
        {
            holderName = null;
            return false;
        }
        holderName = NameOfPlayer(holderId);
        return true;
    }

    /// <summary>
    ///     The player entity above <paramref name="entity" />, not counting itself: a player in a vehicle does not hold the vehicle.
    /// </summary>
    public NitroxId? FindHoldingPlayerId(Entity entity)
    {
        HashSet<NitroxId> visited = [entity.Id];
        NitroxId? parentId = entity.ParentId;
        while (parentId != null && visited.Add(parentId) && entityRegistry.TryGetEntityById(parentId, out Entity? parent))
        {
            if (parent is PlayerEntity)
            {
                return parent.Id;
            }
            parentId = parent.ParentId;
        }
        return null;
    }

    /// <summary>
    ///     For a moment after a pick, a report that the fruit grew back comes from a client that has not heard of the pick yet.
    /// </summary>
    public void NotePicked(NitroxId plantId, int fruitIndex)
    {
        lock (locker)
        {
            Forget(clock());
            TimeSpan gameNow = gameClock();
            ForgetPicks(gameNow);
            recentPicks[(plantId, fruitIndex)] = gameNow;
        }
    }

    public bool PickedLately(NitroxId plantId, int fruitIndex)
    {
        lock (locker)
        {
            return recentPicks.TryGetValue((plantId, fruitIndex), out TimeSpan pickedAt) && gameClock() - pickedAt < RECENT_PICK;
        }
    }

    /// <summary>
    ///     The first player to claim a source and token gets the item; a crafter's result is its crafter's alone for <see cref="CRAFT_RESERVATION" />.
    /// </summary>
    public bool TryClaimSource(ItemSource source, Player sender, [NotNullWhen(false)] out string? winnerName, out bool reserved)
    {
        lock (locker)
        {
            TimeSpan now = clock();
            Forget(now);
            reserved = false;

            if (crafts.TryGetValue(source.SourceId, out Craft? craft) && craft.CrafterName != sender.Name && now < craft.ReadyAt + CRAFT_RESERVATION)
            {
                winnerName = craft.CrafterName;
                reserved = true;
                lostClaims[(source.SourceId, sender.Name)] = now;
                return false;
            }

            (NitroxId, string) key = (source.SourceId, source.Token ?? "");
            if (sourceClaims.TryGetValue(key, out SourceClaim? claim) && claim.PlayerName != sender.Name)
            {
                winnerName = claim.PlayerName;
                lostClaims[(source.SourceId, sender.Name)] = now;
                return false;
            }
            sourceClaims[key] = new SourceClaim(sender.Name, now);
            // A player who lost a reserved result may take it once the reservation is over; the fabricator then stays emptied
            lostClaims.Remove((source.SourceId, sender.Name));
            winnerName = null;
            return true;
        }
    }

    /// <summary>
    ///     After a lost claim, the change the sender's client makes to the source (a fabricator emptied) must not be kept.
    /// </summary>
    public bool LostClaimLately(NitroxId sourceId, Player sender)
    {
        lock (locker)
        {
            TimeSpan now = clock();
            Forget(now);
            return lostClaims.ContainsKey((sourceId, sender.Name));
        }
    }

    /// <summary>
    ///     A new craft may only start on an empty fabricator; a result may only be taken by whoever it is kept for.
    /// </summary>
    public bool AcceptCrafterUpdate(NitroxId crafterId, CrafterMetadata? stored, CrafterMetadata update, Player sender)
    {
        bool startsCraft = update.Duration > 0 && update.TechType != null && update.TechType.Name != "None" && update.Amount > 0;
        if (startsCraft)
        {
            if (stored != null && stored.TechType != null && stored.TechType.Name != "None" && stored.Amount > 0 && stored.StartTime != update.StartTime)
            {
                return false;
            }
            lock (locker)
            {
                crafts[crafterId] = new Craft(sender.Name, clock() + TimeSpan.FromSeconds(update.Duration));
            }
            return true;
        }

        lock (locker)
        {
            TimeSpan now = clock();
            Forget(now);
            if (lostClaims.ContainsKey((crafterId, sender.Name)))
            {
                return false;
            }
            if (crafts.TryGetValue(crafterId, out Craft? craft) && craft.CrafterName != sender.Name && now < craft.ReadyAt + CRAFT_RESERVATION)
            {
                return false;
            }
            return true;
        }
    }

    public bool TryTakeSlot(InstalledModuleEntity module, Player sender, [NotNullWhen(false)] out string? occupantInstaller)
    {
        if (module.ParentId != null && entityRegistry.TryGetEntityById(module.ParentId, out Entity? parent) &&
            parent.ChildEntities.OfType<InstalledModuleEntity>().Any(other => other.Slot == module.Slot && other.Id != module.Id))
        {
            lock (locker)
            {
                occupantInstaller = slotInstallers.GetValueOrDefault((module.ParentId, module.Slot), SOMEONE);
            }
            return false;
        }
        lock (locker)
        {
            if (module.ParentId != null)
            {
                slotInstallers[(module.ParentId, module.Slot)] = sender.Name;
            }
        }
        occupantInstaller = null;
        return true;
    }

    public bool TryTakeBatterySlot(InstalledBatteryEntity battery, [NotNullWhen(false)] out string? occupantHolder)
    {
        if (battery.ParentId != null && entityRegistry.TryGetEntityById(battery.ParentId, out Entity? parent) &&
            parent.ChildEntities.OfType<InstalledBatteryEntity>().Any(other => other.StorageRootPath == battery.StorageRootPath && other.Id != battery.Id))
        {
            occupantHolder = SOMEONE;
            return false;
        }
        occupantHolder = null;
        return true;
    }

    public string NameOfPlayer(NitroxId? playerId)
    {
        return playerManager.GetAllPlayers().FirstOrDefault(player => player.GameObjectId == playerId)?.Name ?? SOMEONE;
    }

    private void Forget(TimeSpan now)
    {
        foreach ((NitroxId, string) key in sourceClaims.Where(pair => now - pair.Value.Time > SOURCE_CLAIM_LIFETIME).Select(pair => pair.Key).ToList())
        {
            sourceClaims.Remove(key);
        }
        foreach ((NitroxId, string) key in lostClaims.Where(pair => now - pair.Value > SOURCE_CLAIM_LIFETIME).Select(pair => pair.Key).ToList())
        {
            lostClaims.Remove(key);
        }
        foreach (NitroxId key in crafts.Where(pair => now > pair.Value.ReadyAt + CRAFT_RESERVATION).Select(pair => pair.Key).ToList())
        {
            crafts.Remove(key);
        }
    }

    private void ForgetPicks(TimeSpan gameNow)
    {
        foreach ((NitroxId, int) key in recentPicks.Where(pair => gameNow - pair.Value >= RECENT_PICK).Select(pair => pair.Key).ToList())
        {
            recentPicks.Remove(key);
        }
    }

    private static Func<TimeSpan> CreateClock()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        return () => stopwatch.Elapsed;
    }

    private sealed record SourceClaim(string PlayerName, TimeSpan Time);

    private sealed record Craft(string CrafterName, TimeSpan ReadyAt);
}

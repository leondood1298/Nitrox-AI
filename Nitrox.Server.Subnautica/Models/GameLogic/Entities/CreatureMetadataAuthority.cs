using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Keeps a creature's infection and its other lasting state in its one metadata slot. Clients send a creature's
///     infection as <see cref="CreatureInfectionMetadata" /> whatever creature metadata it has, so that a cured Reaper keeps
///     its leash position and a Sea Treader its path.
/// </summary>
internal static class CreatureMetadataAuthority
{
    /// <summary>
    ///     Only the player who simulates a creature decides its infection; the others apply what they are told.
    /// </summary>
    public static bool IsFromSimulatingPlayer(Player? simulatingPlayer, Player sender)
    {
        // Compared by session: Player's == compares the PeerId
        return simulatingPlayer != null && simulatingPlayer.SessionId == sender.SessionId;
    }

    /// <returns>
    ///     True if an update brings another size than the one the server already holds: a game that missed the size the
    ///     creature's first simulating game decided rolled its own. The size is kept, and that game is told it.
    /// </returns>
    public static bool BringsOtherSize(EntityMetadata? stored, CreatureMetadata requested)
    {
        return requested is CreatureInfectionMetadata { HasSize: true } infection && stored is CreatureMetadata { HasSize: true } storedCreature &&
               storedCreature.Size != infection.Size;
    }

    /// <summary>
    ///     Keeps a health report of the creature's simulating player with the creature, so that a game that spawns it later
    ///     (also after a restart) starts from it, as a single-player save keeps LiveMixin.health and tempDamage.
    /// </summary>
    /// <returns>What to store, or null when the creature holds another kind of state.</returns>
    public static CreatureMetadata? WithReportedHealth(EntityMetadata? stored, float health, float tempDamage)
    {
        CreatureMetadata? creature = stored switch
        {
            CreatureMetadata storedCreature => storedCreature,
            // Nothing decided but the health: the creature's own metadata merges into it later (see Merge)
            null => new CreatureInfectionMetadata(CreatureMetadata.UNDECIDED),
            _ => null
        };
        if (creature != null)
        {
            creature.Health = health;
            creature.TempDamage = tempDamage;
        }
        return creature;
    }

    /// <returns>What to store, or null when the update must be refused.</returns>
    public static CreatureMetadata? Merge(EntityMetadata? stored, CreatureMetadata requested)
    {
        if (requested is CreatureInfectionMetadata infection)
        {
            switch (stored)
            {
                case CreatureMetadata storedCreature:
                    // A hero peeper's enzyme is sent with an infection nobody has decided yet. The leash and size of a
                    // creature are sent the same way, by its simulating player; its size only once.
                    storedCreature.TakeDecidedFrom(infection);
                    return storedCreature;
                case null:
                    infection.KeepHealthFrom(null);
                    return infection;
                default:
                    // Another kind of state (a corpse's decay) would be lost
                    return null;
            }
        }

        // A baby's drops only add up: a copy that missed some must not give it its dropped balls back
        if (requested is SeaEmperorBabyMetadata baby && stored is SeaEmperorBabyMetadata storedBaby && storedBaby.DropCount > baby.DropCount)
        {
            requested = new SeaEmperorBabyMetadata(baby.Scale, storedBaby.DropCount, baby.DropLimit, baby.InfectedAmount, baby.EnzymeEndTime);
        }

        // Health only changes through the simulating player's CreatureHealthChanged (see WithReportedHealth)
        requested.KeepHealthFrom(stored as CreatureMetadata);
        // Infection only changes through CreatureInfectionMetadata, which keeps the stored value up to date. The value in
        // other creature metadata comes from the sender's copy and only counts when nothing has been decided yet.
        if (stored is CreatureMetadata storedMetadata)
        {
            if (CreatureMetadata.IsDecided(storedMetadata.InfectedAmount))
            {
                requested.InfectedAmount = storedMetadata.InfectedAmount;
            }
            requested.EnzymeEndTime = Math.Max(requested.EnzymeEndTime, storedMetadata.EnzymeEndTime);
            // Metadata of the creature's own kind (a Stalker's friend, a Sand Shark's burrow) does not carry these
            requested.KeepKnownBodyFrom(storedMetadata);
        }
        return requested;
    }
}

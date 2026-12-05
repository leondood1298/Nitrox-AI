using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Keeps a creature's infection and other lasting state in its one metadata slot, so a cured Reaper keeps its leash position.
/// </summary>
internal static class CreatureMetadataAuthority
{
    public static bool IsFromSimulatingPlayer(Player? simulatingPlayer, Player sender)
    {
        // Player's == compares the PeerId
        return simulatingPlayer != null && simulatingPlayer.SessionId == sender.SessionId;
    }

    // A client that missed the decided size rolled its own; the stored size is kept and that client is told it
    public static bool BringsOtherSize(EntityMetadata? stored, CreatureMetadata requested)
    {
        return requested is CreatureInfectionMetadata { HasSize: true } infection && stored is CreatureMetadata { HasSize: true } storedCreature &&
               storedCreature.Size != infection.Size;
    }

    // A client that spawns the creature later starts from this health, as a single-player save keeps LiveMixin.health and tempDamage
    public static CreatureMetadata? WithReportedHealth(EntityMetadata? stored, float health, float tempDamage)
    {
        CreatureMetadata? creature = stored switch
        {
            CreatureMetadata storedCreature => storedCreature,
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

    public static CreatureMetadata? Merge(EntityMetadata? stored, CreatureMetadata requested)
    {
        if (requested is CreatureInfectionMetadata infection)
        {
            switch (stored)
            {
                case CreatureMetadata storedCreature:
                    storedCreature.TakeDecidedFrom(infection);
                    return storedCreature;
                case null:
                    infection.KeepHealthFrom(null);
                    return infection;
                default:
                    return null;
            }
        }

        // A baby's drops only add up
        if (requested is SeaEmperorBabyMetadata baby && stored is SeaEmperorBabyMetadata storedBaby && storedBaby.DropCount > baby.DropCount)
        {
            requested = new SeaEmperorBabyMetadata(baby.Scale, storedBaby.DropCount, baby.DropLimit, baby.InfectedAmount, baby.EnzymeEndTime);
        }

        // Health only changes through CreatureHealthChanged, infection only through CreatureInfectionMetadata
        requested.KeepHealthFrom(stored as CreatureMetadata);
        if (stored is CreatureMetadata storedMetadata)
        {
            if (CreatureMetadata.IsDecided(storedMetadata.InfectedAmount))
            {
                requested.InfectedAmount = storedMetadata.InfectedAmount;
            }
            requested.EnzymeEndTime = Math.Max(requested.EnzymeEndTime, storedMetadata.EnzymeEndTime);
            requested.KeepKnownBodyFrom(storedMetadata);
        }
        return requested;
    }
}

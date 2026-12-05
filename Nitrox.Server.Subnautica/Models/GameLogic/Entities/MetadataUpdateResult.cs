using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

internal readonly record struct MetadataUpdateResult(MetadataUpdateOutcome Outcome, EntityMetadata? Metadata)
{
    public static MetadataUpdateResult Reject { get; } = new(MetadataUpdateOutcome.REJECT, null);

    // Sending it back to the sender would undo what its simulation did during the round trip
    public static MetadataUpdateResult Accept(EntityMetadata accepted) => new(MetadataUpdateOutcome.ACCEPT, accepted);

    public static MetadataUpdateResult AcceptAndEcho(EntityMetadata accepted) => new(MetadataUpdateOutcome.ACCEPT_AND_ECHO, accepted);

    public static MetadataUpdateResult RejectAndCorrect(EntityMetadata stored) => new(MetadataUpdateOutcome.REJECT_AND_CORRECT, stored);
}

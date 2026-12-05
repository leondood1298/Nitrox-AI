namespace NitroxClient.GameLogic;

/// <summary>
///     Who draws base power for a consumer whose update runs on every client (<see cref="BasePowerConsumptionForwarder.GetSharedConsumerDraw" />).
/// </summary>
public enum SharedConsumerDraw
{
    // Another player simulates the consumer and draws for it.
    NONE,
    // We simulate the consumer: we draw, and report what comes from other players' sources.
    DRAW_AND_REPORT,
    // Not a synchronized entity; it behaves as in the game.
    LOCAL_ONLY
}

namespace NitroxClient.GameLogic;

/// <summary>
///     What we do with energy a remote player took from a source we simulate, see <see cref="BasePowerSources.DecideForwardedDraw" />.
/// </summary>
public enum ForwardedDraw
{
    IGNORE,

    APPLY,

    // The source does not exist on this client: give its simulation back
    HAND_BACK
}

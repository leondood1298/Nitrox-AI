namespace NitroxClient.GameLogic;

/// <summary>
///     What becomes of another player's body that is no longer there.
/// </summary>
public static class RemoteBodyRules
{
    /// <summary>
    ///     A body made once and gone while its player is still in the game was destroyed by something else (a player killed
    ///     with a Bleeder on them lost theirs in the other games): it is made again. A body never made yet waits for the
    ///     player's entity, and the body of a player who left stays gone.
    /// </summary>
    /// <param name="madeBefore">The body was made once.</param>
    /// <param name="playerRemoved">The player left this game.</param>
    public static bool ShouldRebuild(bool madeBefore, bool playerRemoved) => madeBefore && !playerRemoved;
}

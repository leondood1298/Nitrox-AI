namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     A remote body's <see cref="ArmsController" /> takes the local <see cref="Player" /> in <c>ArmsController.Start</c>,
///     so its animation events would act on the local player's hand and tool.
/// </summary>
public static class RemoteArms
{
    public static bool IsRemote(ArmsController arms)
    {
        return Player.main && arms && Player.main.armsController != arms;
    }

    public static bool TryGetRemotePlayer(ArmsController arms, out RemotePlayer remotePlayer)
    {
        remotePlayer = null;
        if (!IsRemote(arms))
        {
            return false;
        }
        RemotePlayerIdentifier identifier = arms.GetComponentInParent<RemotePlayerIdentifier>();
        if (!identifier)
        {
            return false;
        }
        remotePlayer = identifier.RemotePlayer;
        return remotePlayer != null;
    }
}

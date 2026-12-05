namespace Nitrox.Server.Subnautica.Models.GameLogic;

// Saved with the player and copied into the context, which is what the other clients are told
internal static class PlayerMutes
{
    public static void Set(Player player, bool muted)
    {
        player.IsMuted = muted;
        if (player.PlayerContext != null)
        {
            player.PlayerContext.IsMuted = muted;
        }
    }
}

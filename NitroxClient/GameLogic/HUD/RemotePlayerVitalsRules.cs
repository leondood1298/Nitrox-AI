using Nitrox.Model.DataStructures.GameLogic;

namespace NitroxClient.GameLogic.HUD;

// The bars above a remote player show only near them, and only those their game mode uses
public static class RemotePlayerVitalsRules
{
    public const float BARS_VISIBLE_DISTANCE = 30f;

    public static bool ShowsHealthAndOxygen(SubnauticaGameMode gameMode, float distance)
    {
        return gameMode != SubnauticaGameMode.CREATIVE && distance <= BARS_VISIBLE_DISTANCE;
    }

    public static bool ShowsFoodAndWater(SubnauticaGameMode gameMode, float distance)
    {
        return gameMode is SubnauticaGameMode.SURVIVAL or SubnauticaGameMode.HARDCORE && distance <= BARS_VISIBLE_DISTANCE;
    }
}

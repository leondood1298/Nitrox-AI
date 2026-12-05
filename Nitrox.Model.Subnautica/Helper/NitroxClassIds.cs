using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Model.Subnautica.Helper;

// For objects the game makes without a PrefabIdentifier; each has its own spawner on the client
public static class NitroxClassIds
{
    // VoidGhostLeviathansSpawner makes it from a template in the Essentials scene
    public const string VOID_GHOST_LEVIATHAN = "24d215e7-68e8-4dd2-87a3-83a2a0d9b742";

    // The game never saves a void Ghost: it is removed once the player is far away
    public static bool IsSaved(Entity entity) => entity is not WorldEntity { ClassId: VOID_GHOST_LEVIATHAN };
}

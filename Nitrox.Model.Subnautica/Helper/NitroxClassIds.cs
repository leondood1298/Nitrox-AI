using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Model.Subnautica.Helper;

/// <summary>
///     Class ids Nitrox gives to objects that the game makes from a prefab without a class id (no PrefabIdentifier), so that
///     an entity can name them. No game can load these from its prefab database: each has its own spawner in the client.
/// </summary>
public static class NitroxClassIds
{
    /// <summary>
    ///     A Ghost Leviathan of the void (GhostLeviatanVoid). VoidGhostLeviathansSpawner makes it from a template in the
    ///     Essentials scene that has no PrefabIdentifier; every game has that template.
    /// </summary>
    public const string VOID_GHOST_LEVIATHAN = "24d215e7-68e8-4dd2-87a3-83a2a0d9b742";

    /// <summary>
    ///     Whether the entity is kept in the save. The game itself never saves a void Ghost: it is made while a player is in
    ///     the void and removed once that player is far, so after a restart it would only be removed again.
    /// </summary>
    public static bool IsSaved(Entity entity) => entity is not WorldEntity { ClassId: VOID_GHOST_LEVIATHAN };
}

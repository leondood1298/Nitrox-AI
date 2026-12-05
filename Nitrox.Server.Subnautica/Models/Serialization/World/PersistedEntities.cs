using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.Serialization.World;

/// <summary>
///     Writes and reads the entities not under the global root in <see cref="EntityData" />: the top ones in the list,
///     every other inside its parent. Entities under a global root entity go with it in <see cref="GlobalRootData" />.
/// </summary>
internal static class PersistedEntities
{
    // An entity whose parent is not saved (the contents of a destroyed Cyclops) is left out with it
    public static List<Entity> SelectForSave(IEnumerable<Entity> entitiesExceptGlobalRoot)
    {
        return [.. entitiesExceptGlobalRoot.Where(entity => entity.ParentId == null)];
    }

    /// <summary>
    ///     A flat list of each entity once, every child inside its parent again, without orphans or exact copies of the
    ///     game's serialized objects.
    /// </summary>
    public static LoadedEntities PrepareLoaded(List<Entity> topEntities, IEnumerable<GlobalRootEntity> globalRootEntities)
    {
        // A dropped tool's battery could be saved twice under one id; the last copy holds the charge
        int duplicateChildren = 0;
        HashSet<NitroxId> globalRootTreeIds = [];
        foreach (GlobalRootEntity globalRootEntity in globalRootEntities)
        {
            duplicateChildren += EntityRegistry.KeepLastChildPerId(globalRootEntity);
            CollectIds(globalRootEntity, globalRootTreeIds);
        }
        foreach (Entity topEntity in topEntities)
        {
            duplicateChildren += EntityRegistry.KeepLastChildPerId(topEntity);
        }

        // A child listed both at the top and inside its parent: the top copy is kept
        Dictionary<NitroxId, Entity> entitiesById = [];
        int copiesOfGlobalRootChildren = 0;
        foreach (Entity entity in topEntities.Concat(topEntities.SelectMany(Descendants)))
        {
            if (globalRootTreeIds.Contains(entity.Id))
            {
                copiesOfGlobalRootChildren++;
                continue;
            }
            entitiesById.TryAdd(entity.Id, entity);
        }

        foreach (Entity entity in entitiesById.Values)
        {
            entity.ChildEntities.Clear();
        }

        Dictionary<NitroxId, bool> belongs = [];
        List<Entity> kept = [];
        int orphans = 0;
        foreach (Entity entity in entitiesById.Values)
        {
            if (Belongs(entity, entitiesById, belongs))
            {
                kept.Add(entity);
            }
            else
            {
                orphans++;
            }
        }

        int duplicates = RemoveSerializedDuplicates(kept);

        foreach (Entity entity in kept)
        {
            if (entity.ParentId != null && entitiesById.TryGetValue(entity.ParentId, out Entity? parentEntity))
            {
                parentEntity.ChildEntities.Add(entity);
                if (entity is WorldEntity worldEntity && parentEntity is WorldEntity parentWorldEntity)
                {
                    worldEntity.Transform.SetParent(parentWorldEntity.Transform, false);
                }
            }
        }

        return new LoadedEntities(kept, orphans, duplicates, copiesOfGlobalRootChildren, duplicateChildren);
    }

    /// <summary>
    ///     Keeps the first of the game's serialized objects that are alike: same cell, level, position and component bytes.
    /// </summary>
    public static int RemoveSerializedDuplicates(List<Entity> entities)
    {
        HashSet<string> seen = [];
        return entities.RemoveAll(entity => entity is SerializedWorldEntity { ParentId: null } serialized && !seen.Add(KeyOf(serialized)));
    }

    private static string KeyOf(SerializedWorldEntity entity)
    {
        StringBuilder key = new();
        key.Append(entity.BatchId).Append('|').Append(entity.CellId).Append('|').Append(entity.Level).Append('|')
           .Append(entity.Transform.LocalPosition.X.ToString("R")).Append(',')
           .Append(entity.Transform.LocalPosition.Y.ToString("R")).Append(',')
           .Append(entity.Transform.LocalPosition.Z.ToString("R"));
        foreach (SerializedComponent component in entity.Components)
        {
            key.Append('|').Append(component.TypeName).Append(':').Append(component.IsEnabled).Append(':').Append(Convert.ToBase64String(component.Data ?? []));
        }
        return key.ToString();
    }

    /// <summary>
    ///     An entity belongs if it is at the top or its parent belongs. A global root parent does not count: its children are read from <see cref="GlobalRootData" />.
    /// </summary>
    private static bool Belongs(Entity entity, Dictionary<NitroxId, Entity> entitiesById, Dictionary<NitroxId, bool> belongs)
    {
        List<Entity> chain = [];
        Entity? current = entity;
        bool result;
        while (true)
        {
            if (belongs.TryGetValue(current.Id, out bool known))
            {
                result = known;
                break;
            }
            if (current.ParentId == null)
            {
                result = true;
                chain.Add(current);
                break;
            }
            chain.Add(current);
            // A missing parent or a loop leaves the whole chain out
            if (!entitiesById.TryGetValue(current.ParentId, out Entity? parent) || chain.Contains(parent))
            {
                result = false;
                break;
            }
            current = parent;
        }
        foreach (Entity link in chain)
        {
            belongs[link.Id] = result;
        }
        return result;
    }

    private static IEnumerable<Entity> Descendants(Entity entity)
    {
        foreach (Entity child in entity.ChildEntities)
        {
            yield return child;
            foreach (Entity descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static void CollectIds(Entity entity, HashSet<NitroxId> ids)
    {
        ids.Add(entity.Id);
        foreach (Entity child in entity.ChildEntities)
        {
            CollectIds(child, ids);
        }
    }

    public sealed record LoadedEntities(List<Entity> Entities, int Orphans, int SerializedDuplicates, int CopiesOfGlobalRootChildren, int DuplicateChildren);
}

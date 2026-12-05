using System.Collections.Generic;
using System.Linq;
using BinaryPack;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Deep copies of entity hierarchies, to read or send while packet processors keep changing the live ones.
///     The serializer reads a list's count and then its items unchecked, so a copy is checked for missing children and made again if torn.
/// </summary>
internal static class EntityCopies
{
    private const int ATTEMPTS = 3;

    /// <param name="torn">True if every attempt was torn; the last copy is returned with its missing children left out.</param>
    public static List<T> Copy<T>(IReadOnlyList<T> entities, out bool torn) where T : Entity
    {
        List<Entity>? copy = null;
        for (int attempt = 1; attempt <= ATTEMPTS; attempt++)
        {
            try
            {
                Holder read = BinaryConverter.Deserialize<Holder>(BinaryConverter.Serialize(new Holder { Entities = [.. entities] }));
                copy = read.Entities ?? [];
                if (IsWhole(copy))
                {
                    torn = false;
                    return copy.Cast<T>().ToList();
                }
            }
            catch (Exception) when (attempt < ATTEMPTS)
            {
                // A collection resized under the serializer
            }
        }

        torn = true;
        copy ??= [];
        RemoveMissing(copy);
        return copy.Cast<T>().ToList();
    }

    internal static bool IsWhole(IEnumerable<Entity?> entities)
    {
        foreach (Entity? entity in entities)
        {
            if (entity == null || entity.ChildEntities == null || !IsWhole(entity.ChildEntities))
            {
                return false;
            }
        }
        return true;
    }

    private static void RemoveMissing(List<Entity> entities)
    {
        entities.RemoveAll(entity => entity == null);
        foreach (Entity entity in entities)
        {
            entity.ChildEntities ??= [];
            RemoveMissing(entity.ChildEntities);
        }
    }

    public sealed class Holder
    {
        public List<Entity>? Entities { get; set; }
    }
}

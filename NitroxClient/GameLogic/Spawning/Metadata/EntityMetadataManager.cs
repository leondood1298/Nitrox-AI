using System;
using System.Collections.Generic;
using System.Linq;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata;

public class EntityMetadataManager
{
    private readonly Dictionary<Type, IEntityMetadataExtractor> extractors;
    private readonly Dictionary<Type, IEntityMetadataProcessor> processors;

    /// <summary>
    /// As it takes some time spawning lots of entities, it can happen that we receive metadata updates for those which are still in the queue.
    /// Therefore we list the updates which happened while we didn't have the said objects loaded
    /// </summary>
    // Kept per kind, as an entity can get more than one (a creature gets its own and its infection, leash or size)
    private readonly Dictionary<NitroxId, Dictionary<Type, EntityMetadata>> newerMetadataById = new();

    public EntityMetadataManager(IEnumerable<IEntityMetadataExtractor> extractors, IEnumerable<IEntityMetadataProcessor> processors)
    {
        this.extractors = extractors.ToDictionary(p => p.GetType().BaseType.GetGenericArguments()[0]);
        this.processors = processors.ToDictionary(p => p.GetType().BaseType.GetGenericArguments()[0]);
    }

    public Optional<EntityMetadata> Extract(object o)
    {
        if (extractors.TryGetValue(o.GetType(), out IEntityMetadataExtractor extractor))
        {
            return extractor.From(o);
        }

        return Optional.Empty;
    }

    public Optional<EntityMetadata> Extract(GameObject o)
    {
        foreach (Component component in o.GetComponents<Component>())
        {
            if (extractors.TryGetValue(component.GetType(), out IEntityMetadataExtractor extractor))
            {
                Optional<EntityMetadata> metadata = extractor.From(component);
                if (metadata.HasValue)
                {
                    return metadata;
                }
            }
        }

        return Optional.Empty;
    }

    public bool TryExtract(object o, out EntityMetadata metadata)
    {
        Optional<EntityMetadata> opMetadata = Extract(o);
        metadata = opMetadata.Value;
        return opMetadata.HasValue;
    }

    public Optional<IEntityMetadataProcessor> FromMetaData(EntityMetadata metadata)
    {
        if (metadata != null && processors.TryGetValue(metadata.GetType(), out IEntityMetadataProcessor processor))
        {
            return Optional.Of(processor);
        }

        return Optional.Empty;
    }

    /// <param name="spawnContinues">
    ///     True when metadata will be applied once more at the end of the spawn; what is applied now is kept so that application cannot put the older state back.
    /// </param>
    public void ApplyMetadata(GameObject gameObject, EntityMetadata metadata, bool spawnContinues = false)
    {
        // In case a metadata update was received while this entity was in the spawn queue
        if (gameObject.TryGetNitroxId(out NitroxId objectId))
        {
            // A creature spawned without metadata may have been sent its infection, leash or size meanwhile
            metadata ??= WaitingCreatureUpdate(objectId);
            if (metadata != null)
            {
                metadata = TakeNewest(objectId, metadata, spawnContinues);
            }
        }
        Optional<IEntityMetadataProcessor> metadataProcessor = FromMetaData(metadata);

        if (metadataProcessor.HasValue)
        {
            metadataProcessor.Value.ProcessMetadata(gameObject, metadata);
        }
    }

    internal EntityMetadata TakeNewest(NitroxId entityId, EntityMetadata metadata, bool spawnContinues)
    {
        Type kind = metadata.GetType();
        if (newerMetadataById.TryGetValue(entityId, out Dictionary<Type, EntityMetadata> newerByType))
        {
            if (newerByType.TryGetValue(kind, out EntityMetadata newMetadata))
            {
                metadata = newMetadata;
                newerByType.Remove(kind);
            }
            // A creature's infection, leash and size come as CreatureInfectionMetadata whatever creature metadata it has
            if (metadata is CreatureMetadata creatureMetadata and not CreatureInfectionMetadata &&
                newerByType.TryGetValue(typeof(CreatureInfectionMetadata), out EntityMetadata creatureUpdate))
            {
                creatureMetadata.TakeDecidedFrom((CreatureInfectionMetadata)creatureUpdate);
                newerByType.Remove(typeof(CreatureInfectionMetadata));
            }
            if (newerByType.Count == 0)
            {
                newerMetadataById.Remove(entityId);
            }
        }
        if (spawnContinues)
        {
            RegisterNewerMetadata(entityId, metadata);
        }
        return metadata;
    }

    internal EntityMetadata WaitingCreatureUpdate(NitroxId entityId)
    {
        return newerMetadataById.TryGetValue(entityId, out Dictionary<Type, EntityMetadata> newerByType) &&
               newerByType.TryGetValue(typeof(CreatureInfectionMetadata), out EntityMetadata waiting)
            ? waiting
            : null;
    }

    /// <summary>
    ///     True between a spawner's own application of metadata and the final one (see <see cref="ApplyMetadata" />).
    /// </summary>
    public bool IsAwaitingSpawnEnd(NitroxId entityId, EntityMetadata metadata)
    {
        return newerMetadataById.TryGetValue(entityId, out Dictionary<Type, EntityMetadata> newerByType) && newerByType.ContainsKey(metadata.GetType());
    }

    public void RegisterNewerMetadata(NitroxId entityId, EntityMetadata metadata)
    {
        if (!newerMetadataById.TryGetValue(entityId, out Dictionary<Type, EntityMetadata> newerByType))
        {
            newerMetadataById[entityId] = newerByType = [];
        }
        // Each creature update decides only some fields: a later one (a leash) must not drop what an earlier one decided (a size)
        if (metadata is CreatureInfectionMetadata newer && newerByType.TryGetValue(typeof(CreatureInfectionMetadata), out EntityMetadata waiting))
        {
            metadata = CreatureMetadataUpdates.Merge((CreatureInfectionMetadata)waiting, newer);
        }
        newerByType[metadata.GetType()] = metadata;
    }

    public void ClearNewerMetadata()
    {
        newerMetadataById.Clear();
    }
}

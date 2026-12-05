using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities.Spawning;

// Keeps nothing: SpawnedBatches knows which batches are done, and the registry owns the entities
internal interface IBatchEntityGenerator
{
    Task<List<Entity>> GenerateAsync(NitroxInt3 batchId, bool fullCacheCreation);
}

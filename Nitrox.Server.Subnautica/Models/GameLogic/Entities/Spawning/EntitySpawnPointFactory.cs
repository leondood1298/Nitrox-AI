using System.Collections.Generic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.UnityStubs;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities.Spawning;

public abstract class EntitySpawnPointFactory
{
    /// <param name="spawnPointsById">The spawn points so far from the same batch file, so a child finds its parent; belongs to one parse.</param>
    public abstract List<EntitySpawnPoint> From(AbsoluteEntityCell absoluteEntityCell, NitroxTransform transform, GameObject gameObject, Dictionary<string, EntitySpawnPoint> spawnPointsById);
}

using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Collected time capsules with their encyclopedia content. The game keeps it in TimeCapsuleContentProvider, which only
///     the collecting client fills from the online service.
/// </summary>
internal sealed class CollectedTimeCapsules
{
    private readonly Dictionary<string, CollectedTimeCapsule> capsulesById = [];
    private readonly Lock locker = new();

    public bool Add(CollectedTimeCapsule? capsule)
    {
        if (capsule == null || string.IsNullOrWhiteSpace(capsule.Id))
        {
            return false;
        }

        lock (locker)
        {
            return capsulesById.TryAdd(capsule.Id, capsule);
        }
    }

    public List<CollectedTimeCapsule> GetAll()
    {
        lock (locker)
        {
            return capsulesById.Values.OrderBy(capsule => capsule.Id, StringComparer.Ordinal).ToList();
        }
    }

    public void Load(IEnumerable<CollectedTimeCapsule>? saved)
    {
        lock (locker)
        {
            capsulesById.Clear();
            foreach (CollectedTimeCapsule capsule in saved ?? [])
            {
                if (capsule != null && !string.IsNullOrWhiteSpace(capsule.Id))
                {
                    capsulesById.TryAdd(capsule.Id, capsule);
                }
            }
        }
    }
}

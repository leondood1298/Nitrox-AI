using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic.FMOD;

/// <summary>
///     Looping sounds remote players started on entities, so an entity we load later starts its loops from here.
/// </summary>
public sealed class RemoteSoundLoops
{
    private readonly Dictionary<NitroxId, Dictionary<string, float>> volumesByEntity = [];

    public void Started(NitroxId id, string assetPath, float volume)
    {
        if (!volumesByEntity.TryGetValue(id, out Dictionary<string, float> volumes))
        {
            volumesByEntity[id] = volumes = [];
        }
        volumes[assetPath] = volume;
    }

    public void Stopped(NitroxId id, string assetPath)
    {
        if (volumesByEntity.TryGetValue(id, out Dictionary<string, float> volumes) && volumes.Remove(assetPath) && volumes.Count == 0)
        {
            volumesByEntity.Remove(id);
        }
    }

    public bool TryGetVolume(NitroxId id, string assetPath, out float volume)
    {
        volume = 0f;
        return volumesByEntity.TryGetValue(id, out Dictionary<string, float> volumes) && volumes.TryGetValue(assetPath, out volume);
    }

    public void Clear() => volumesByEntity.Clear();
}

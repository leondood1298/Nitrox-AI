using System;
using UnityEngine;

namespace NitroxClient.GameLogic.FMOD;

/// <summary>
///     Marks an object on which we will shortly replay (through <c>Invoke</c>) what a remote player already did and sent
///     the sound of, so the replay plays and sends nothing.
/// </summary>
public sealed class DelayedSilentReplay : MonoBehaviour
{
    public static void Mark(Component target) => target.gameObject.EnsureComponent<DelayedSilentReplay>();

    public static void Unmark(Component target)
    {
        if (target.TryGetComponent(out DelayedSilentReplay mark))
        {
            DestroyImmediate(mark);
        }
    }

    public static Silence TakeMark(Component target)
    {
        if (!target.TryGetComponent(out DelayedSilentReplay mark))
        {
            return null;
        }
        DestroyImmediate(mark);
        return new Silence();
    }

    public sealed class Silence : IDisposable
    {
        private readonly FMODSoundSuppressor soundSuppressor = FMODSoundSuppressor.Suppress();
        private readonly ReplayedSoundScope replayedSoundScope = ReplayedSoundScope.Enter();

        public void Dispose()
        {
            replayedSoundScope.Dispose();
            soundSuppressor.Dispose();
        }
    }
}

using System.Collections;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
///     Restarts a Lifepod power cell's refill coroutine (RegeneratePowerSource.Start) on every activation, as
///     LightmappedPrefabs deactivating the pod's scene stops it and Unity never calls Start again.
/// </summary>
public sealed class EscapePodCellRegeneration : MonoBehaviour
{
    private RegeneratePowerSource regeneration;

    public static void EnsureOn(RegeneratePowerSource regeneratePowerSource)
    {
        EscapePodCellRegeneration restarter = regeneratePowerSource.gameObject.EnsureComponent<EscapePodCellRegeneration>();
        if (restarter.regeneration)
        {
            return;
        }
        restarter.regeneration = regeneratePowerSource;
        if (restarter.isActiveAndEnabled)
        {
            restarter.Restart();
        }
    }

    private void OnEnable()
    {
        // Not set yet when OnEnable runs inside AddComponent; EnsureOn restarts it then
        if (regeneration)
        {
            Restart();
        }
    }

    private void Restart()
    {
        StopAllCoroutines();
        StartCoroutine(RestartNextFrame());
    }

    private IEnumerator RestartNextFrame()
    {
        // A cell activated for the first time this frame still gets its own Start, which would start a second loop
        yield return null;
        if (!regeneration || !regeneration.isActiveAndEnabled)
        {
            yield break;
        }
        regeneration.StopAllCoroutines();
        regeneration.StartCoroutine(regeneration.Start());
    }
}

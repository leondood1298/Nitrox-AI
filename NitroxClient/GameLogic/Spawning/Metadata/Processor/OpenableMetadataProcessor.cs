using System.Collections;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class OpenableMetadataProcessor : EntityMetadataProcessor<OpenableMetadata>
{
    // The game has no way to set a door without animating it
    private const float SWING_DURATION = 0.1f;

    public override void ProcessMetadata(GameObject gameObject, OpenableMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out Openable openable))
        {
            Log.Error($"Could not find Openable on {gameObject.name}");
            return;
        }
        CoroutineHost.StartCoroutine(ApplyAfterStart(openable, metadata.IsOpen));
    }

    // Openable.Start takes the door's rotations from where it is and its open flag, so the state is applied after it
    private static IEnumerator ApplyAfterStart(Openable openable, bool isOpen)
    {
        yield return null;
        if (!openable || openable.isOpen == isOpen)
        {
            yield break;
        }
        using (PacketSuppressor<OpenableStateChanged>.Suppress())
        {
            openable.PlayOpenAnimation(isOpen, SWING_DURATION);
        }
    }
}

using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

/// <summary>
///     Applies to every console under the keypad's entity, as a door can have a keypad on each side.
/// </summary>
public class KeypadMetadataProcessor : EntityMetadataProcessor<KeypadMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, KeypadMetadata metadata)
    {
        KeypadDoorConsole[] keypads = gameObject.GetComponentsInChildren<KeypadDoorConsole>(true);
        if (keypads.Length == 0)
        {
            Log.Warn($"[{nameof(KeypadMetadataProcessor)}] No keypad under {gameObject.name} for {metadata}");
            return;
        }

        foreach (KeypadDoorConsole keypad in keypads)
        {
            // Before the keypad's Start, which shows the keypad or the unlock icon by this flag
            keypad.unlocked = metadata.Unlocked;
            if (metadata.Unlocked)
            {
                keypad.UnlockDoor();
            }
        }

        if (metadata.Unlocked)
        {
            // The door is its own entity, whose state the player who typed the code already sent
            using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
            {
                gameObject.BroadcastMessage("UnlockDoor", SendMessageOptions.DontRequireReceiver);
            }
        }
    }
}

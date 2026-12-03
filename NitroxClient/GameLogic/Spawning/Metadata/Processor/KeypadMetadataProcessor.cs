using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

/// <summary>
///     The state of a keypad prefab's entity, its root. The console is on that root or on one or two children of it (a
///     keypad on each side of the door), so every console under the entity gets the state, as every one of them shows the
///     unlock in the game of the player who typed the code.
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
            // Before the keypad's Start, which shows the keypad or the unlock icon by this flag (a player who joins later)
            keypad.unlocked = metadata.Unlocked;
            if (metadata.Unlocked)
            {
                keypad.UnlockDoor();
            }
        }

        if (metadata.Unlocked)
        {
            // The door patch would report the unlock with the door's current, possibly prefab, state. The door is its own
            // entity and the player who typed the code already sent its state.
            using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
            {
                gameObject.BroadcastMessage("UnlockDoor", SendMessageOptions.DontRequireReceiver);
            }
        }
    }
}

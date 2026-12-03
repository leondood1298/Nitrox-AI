using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The game calls this once the right code was typed (it unlocks without a check). The keypad's state is the metadata
///     of the keypad prefab's entity, which holds one or two keypads: see <see cref="KeypadEntityObject" />.
/// </summary>
public sealed partial class KeypadDoorConsole_AcceptNumberField_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((KeypadDoorConsole t) => t.AcceptNumberField());

    public static void Postfix(KeypadDoorConsole __instance)
    {
        if (KeypadEntityObject(__instance).TryGetIdOrWarn(out NitroxId id))
        {
            KeypadMetadata keypadMetadata = new(__instance.unlocked);
            Resolve<Entities>().BroadcastMetadataUpdate(id, keypadMetadata);
        }
    }

    /// <summary>
    ///     The object that carries the keypad's id. Every keypad prefab has the console either on its root (the Aurora's
    ///     bedroom and captain's quarters keypads, the Degasi base's door console; their <see cref="KeypadDoorConsole.root" />
    ///     is unset) or on a child, with <see cref="KeypadDoorConsole.root" /> naming the prefab's root (the Aurora's cargo
    ///     room, living area, Prawn Suit bay and lab keypads; the last two have a keypad on each side of the door). The id
    ///     is on the prefab's root either way.
    /// </summary>
    private static GameObject KeypadEntityObject(KeypadDoorConsole keypad)
    {
        return keypad.root ? keypad.root : keypad.gameObject;
    }
}

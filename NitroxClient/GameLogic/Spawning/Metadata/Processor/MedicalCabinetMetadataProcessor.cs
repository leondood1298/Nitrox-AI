using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class MedicalCabinetMetadataProcessor : EntityMetadataProcessor<MedicalCabinetMetadata>
{
    // As in MedicalCabinet.OnHandClick
    private const float DOOR_CLOSE_DELAY_AFTER_PICKUP = 2f;

    internal enum DoorChange
    {
        NONE,
        CANCEL_PENDING_TOGGLE,
        TOGGLE_NOW,
        TOGGLE_AFTER_PICKUP
    }

    public override void ProcessMetadata(GameObject gameObject, MedicalCabinetMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out MedicalCabinet cabinet))
        {
            Log.Error($"[{nameof(MedicalCabinetMetadataProcessor)}] Could not find a MedicalCabinet on {gameObject.name}");
            return;
        }

        DoorChange doorChange = GetDoorChange(cabinet.doorOpen, cabinet.IsInvoking(nameof(MedicalCabinet.ToggleDoorState)), cabinet.hasMedKit, metadata);

        // MedicalCabinet.Update only starts the blinking light for a medkit it makes itself
        if (metadata.HasMedKit && !cabinet.IsInvoking(nameof(MedicalCabinet.BlinkRepeat)))
        {
            cabinet.InvokeRepeating(nameof(MedicalCabinet.BlinkRepeat), 0f, 1f);
        }
        cabinet.hasMedKit = metadata.HasMedKit;
        // Set before MedicalCabinet.Start, it also keeps Start from starting its own timer
        cabinet.timeSpawnMedKit = metadata.TimeSpawnMedKit;

        using PacketSuppressor<FMODCustomEmitterPacket> packetSuppressor = PacketSuppressor<FMODCustomEmitterPacket>.Suppress();
        using FMODSoundSuppressor soundSuppressor = FMODSystem.SuppressSubnauticaSounds();
        switch (doorChange)
        {
            case DoorChange.CANCEL_PENDING_TOGGLE:
                cabinet.CancelInvoke(nameof(MedicalCabinet.ToggleDoorState));
                DelayedSilentReplay.Unmark(cabinet);
                break;
            case DoorChange.TOGGLE_NOW:
                cabinet.ToggleDoorState();
                break;
            case DoorChange.TOGGLE_AFTER_PICKUP:
                // It runs after this scope has ended; the mark keeps it as silent
                DelayedSilentReplay.Mark(cabinet);
                cabinet.Invoke(nameof(MedicalCabinet.ToggleDoorState), DOOR_CLOSE_DELAY_AFTER_PICKUP);
                break;
        }
    }

    internal static DoorChange GetDoorChange(bool doorOpen, bool togglePending, bool hadMedKit, MedicalCabinetMetadata target)
    {
        bool doorWillBeOpen = togglePending ? !doorOpen : doorOpen;
        if (doorWillBeOpen == target.DoorOpen)
        {
            return DoorChange.NONE;
        }
        if (togglePending)
        {
            return DoorChange.CANCEL_PENDING_TOGGLE;
        }
        // Another player took the medkit: the door closes after the same delay
        if (doorOpen && hadMedKit && !target.HasMedKit)
        {
            return DoorChange.TOGGLE_AFTER_PICKUP;
        }
        return DoorChange.TOGGLE_NOW;
    }
}

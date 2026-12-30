using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class MapRoomMetadataProcessor : EntityMetadataProcessor<MapRoomMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, MapRoomMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out MapRoomFunctionality mapRoomFunctionality))
        {
            Log.Warn($"[{nameof(MapRoomMetadataProcessor)}] No MapRoomFunctionality component found on {gameObject.name}");
            return;
        }

        // Depends on the room's upgrades, which may have been added just now
        mapRoomFunctionality.UpdateScanRangeAndInterval();
        mapRoomFunctionality.StartScanning(metadata.TypeToScan.ToUnity());
        float elapsedTime = DayNightCycle.main.timePassedAsFloat - metadata.StartTime;
        mapRoomFunctionality.numNodesScanned = Mathf.Max(0, Mathf.FloorToInt(elapsedTime / mapRoomFunctionality.scanInterval));

        uGUI_MapRoomScanner scanner = mapRoomFunctionality.GetComponentInChildren<uGUI_MapRoomScanner>(true);
        scanner.UpdateGUIState();
    }
}
